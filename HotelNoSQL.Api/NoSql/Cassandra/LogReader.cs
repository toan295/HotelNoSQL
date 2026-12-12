using System.Globalization;
using Cassandra;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Domain;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.NoSql.Cassandra;

public record AuditLogRow(string UserId, string ActionType, string? EntityType, string? EntityId, string Result, string? ErrorCode, string? Detail, string? Ip, DateTimeOffset EventTime, Guid EventId);
public record RoomStatusRow(string RoomId, DateTimeOffset ChangedAt, string OldStatus, string NewStatus, string? ChangedBy, string? Note);
public record StayLogRow(DateOnly CheckinDate, DateTimeOffset CheckinTime, string BookingRoomId, string FullName, string? IdType, string? IdNumber, string? Nationality, string RoomNo, DateOnly? ExpectedCheckout);
public record PagedRows<T>(List<T> Items, string? NextPageState);
public record BackfillResult(DateOnly From, DateOnly To, int AuditRows, int RoomStatusRows);

public interface ILogReader
{
    Task<PagedRows<AuditLogRow>> AuditByUserAsync(string user, string month, int limit, string? pageState);
    Task<PagedRows<AuditLogRow>> AuditByActionAsync(string action, DateOnly day, int limit, string? pageState);
    Task<List<RoomStatusRow>> RoomHistoryAsync(string room, string month);
    Task<List<StayLogRow>> StayLogAsync(DateOnly date);
    Task<SearchLogSummary> SearchSummaryAsync(DateOnly day);
    Task<BackfillResult> BackfillAsync(DateOnly from, DateOnly to);
}

public class LogReader : ILogReader
{
    private const string SelAuditUser = "SELECT user_id, action_type, entity_type, entity_id, result, error_code, detail, ip, event_time, event_id FROM audit_by_user WHERE user_id=? AND month=?";
    private const string SelAuditAction = "SELECT user_id, action_type, entity_type, entity_id, result, error_code, detail, ip, event_time, event_id FROM audit_by_action WHERE action_type=? AND day=?";
    private const string SelRoom = "SELECT room_id, changed_at, old_status, new_status, changed_by, note FROM room_status_history WHERE room_id=? AND month=?";
    private const string SelStay = "SELECT checkin_date, checkin_time, booking_room_id, full_name, id_type, id_number, nationality, room_no, expected_checkout FROM stay_log_by_day WHERE checkin_date=?";
    private const string SelSearch = "SELECT searched_at, search_id, keyword, checkin, checkout, guests, result_count FROM search_log_by_day WHERE day=?";
    private const int KichThuocLoBackfill = 200;
    public const int SoNgayBackfillToiDa = 90;

    private readonly CassandraExecutor _exec;
    private readonly HotelNoSQLDbContext _context;
    private readonly ILogSink _sink;

    public LogReader(CassandraExecutor exec, HotelNoSQLDbContext context, ILogSink sink)
    {
        _exec = exec;
        _context = context;
        _sink = sink;
    }

    private static DateOnly? D(LocalDate? l) => l is null ? null : new DateOnly(l.Year, l.Month, l.Day);
    private static LocalDate L(DateOnly d) => new(d.Year, d.Month, d.Day);

    private static byte[]? DecodePageState(string? s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        try { return Convert.FromBase64String(s); }
        catch (FormatException) { throw new ApiException(400, "PAGE_STATE_KHONG_HOP_LE", "pageState không hợp lệ.", "pageState"); }
    }

    private static AuditLogRow ToAudit(Row r) => new(r.GetValue<string>("user_id"), r.GetValue<string>("action_type"), r.GetValue<string?>("entity_type"), r.GetValue<string?>("entity_id"),
        r.GetValue<string>("result"), r.GetValue<string?>("error_code"), r.GetValue<string?>("detail"), r.GetValue<string?>("ip"),
        r.GetValue<DateTimeOffset>("event_time"), r.GetValue<Guid>("event_id"));

    private async Task<PagedRows<AuditLogRow>> Trang(string cql, int limit, string? pageState, params object[] args)
        => await _exec.RunAsync(async (session, stmts) =>
        {
            var stmt = (await stmts.PrepareAsync(session, cql)).Bind(args).SetPageSize(Math.Clamp(limit, 1, 200)).SetAutoPage(false);
            if (DecodePageState(pageState) is { } ps) stmt.SetPagingState(ps);
            var rs = await session.ExecuteAsync(stmt);
            var items = rs.Select(ToAudit).ToList(); // SetAutoPage(false): rs chỉ chứa đúng 1 trang
            return new PagedRows<AuditLogRow>(items, rs.PagingState is { Length: > 0 } next ? Convert.ToBase64String(next) : null);
        });

    public Task<PagedRows<AuditLogRow>> AuditByUserAsync(string user, string month, int limit, string? pageState)
        => Trang(SelAuditUser, limit, pageState, user, month);

    public Task<PagedRows<AuditLogRow>> AuditByActionAsync(string action, DateOnly day, int limit, string? pageState)
        => Trang(SelAuditAction, limit, pageState, action, L(day));

    public Task<List<RoomStatusRow>> RoomHistoryAsync(string room, string month)
        => _exec.RunAsync(async (session, stmts) =>
        {
            var rs = await session.ExecuteAsync((await stmts.PrepareAsync(session, SelRoom)).Bind(room, month));
            return rs.Select(r => new RoomStatusRow(r.GetValue<string>("room_id"), r.GetValue<DateTimeOffset>("changed_at"), r.GetValue<string>("old_status"),
                r.GetValue<string>("new_status"), r.GetValue<string?>("changed_by"), r.GetValue<string?>("note"))).ToList();
        });

    public Task<List<StayLogRow>> StayLogAsync(DateOnly date)
        => _exec.RunAsync(async (session, stmts) =>
        {
            var rs = await session.ExecuteAsync((await stmts.PrepareAsync(session, SelStay)).Bind(L(date)));
            return rs.Select(r => new StayLogRow(D(r.GetValue<LocalDate>("checkin_date"))!.Value, r.GetValue<DateTimeOffset>("checkin_time"), r.GetValue<string>("booking_room_id"),
                r.GetValue<string>("full_name"), r.GetValue<string?>("id_type"), r.GetValue<string?>("id_number"), r.GetValue<string?>("nationality"),
                r.GetValue<string>("room_no"), D(r.GetValue<LocalDate?>("expected_checkout")))).ToList();
        });

    public async Task<SearchLogSummary> SearchSummaryAsync(DateOnly day)
    {
        var rows = await _exec.RunAsync(async (session, stmts) =>
        {
            var rs = await session.ExecuteAsync((await stmts.PrepareAsync(session, SelSearch)).Bind(L(day)));
            return rs.Select(r => new SearchLogRow(r.GetValue<DateTimeOffset>("searched_at"), r.GetValue<Guid>("search_id"), r.GetValue<string?>("keyword"),
                D(r.GetValue<LocalDate?>("checkin")), D(r.GetValue<LocalDate?>("checkout")), r.IsNull("guests") ? null : r.GetValue<int>("guests"), r.GetValue<int>("result_count"))).ToList();
        });
        return SearchLogAggregator.Summarize(day, rows);
    }

    /// <summary>
    /// Đẩy NhatKyThaoTac + LichSuTinhTrangPhong trong khoảng ngày từ SQL sang Cassandra. Idempotent: event_id xác định theo (ThoiGian, MaNhatKy)
    /// và room_status_history khóa theo changed_at nên chạy lại chỉ ghi đè cùng dòng.
    /// </summary>
    public async Task<BackfillResult> BackfillAsync(DateOnly from, DateOnly to)
    {
        if (to < from) throw new ApiException(400, "KHOANG_NGAY_KHONG_HOP_LE", "Ngày kết thúc phải từ ngày bắt đầu trở đi.", "to");
        if (to.DayNumber - from.DayNumber + 1 > SoNgayBackfillToiDa)
            throw new ApiException(400, "KHOANG_NGAY_QUA_DAI", $"Mỗi lần backfill tối đa {SoNgayBackfillToiDa} ngày.", "to");

        var tu = from.ToDateTime(TimeOnly.MinValue);
        var den = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        int audit = 0, phong = 0;
        try
        {
            long lastId = 0;
            while (true)
            {
                var lo = await _context.NhatKyThaoTacs.AsNoTracking()
                    .Where(x => x.ThoiGian >= tu && x.ThoiGian < den && x.MaNhatKy > lastId)
                    .OrderBy(x => x.MaNhatKy).Take(KichThuocLoBackfill).ToListAsync();
                if (lo.Count == 0) break;
                await _sink.WriteAsync(lo.Select(LogMapper.FromNhatKy).Cast<ILogEvent>().ToList());
                audit += lo.Count;
                lastId = lo[^1].MaNhatKy;
            }
            lastId = 0;
            while (true)
            {
                var lo = await _context.LichSuTinhTrangPhongs.AsNoTracking()
                    .Where(x => x.ThoiGian >= tu && x.ThoiGian < den && x.MaLichSu > lastId)
                    .OrderBy(x => x.MaLichSu).Take(KichThuocLoBackfill).ToListAsync();
                if (lo.Count == 0) break;
                await _sink.WriteAsync(lo.Select(LogMapper.FromLichSu).Cast<ILogEvent>().ToList());
                phong += lo.Count;
                lastId = lo[^1].MaLichSu;
            }
        }
        catch (LogSinkUnavailableException)
        {
            throw new ApiException(503, CassandraExecutor.MaLoi, CassandraExecutor.ThongBao);
        }
        return new BackfillResult(from, to, audit, phong);
    }
}
