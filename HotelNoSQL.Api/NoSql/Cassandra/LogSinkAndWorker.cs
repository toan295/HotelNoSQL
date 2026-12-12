using Cassandra;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.NoSql.Cassandra;

/// <summary>Nơi ghi thật một lô sự kiện (Cassandra). Tách interface để worker test được bằng sink giả.</summary>
public interface ILogSink
{
    /// <summary>Ném LogSinkUnavailableException nếu Cassandra không với tới được; lỗi khác = lỗi dữ liệu/câu lệnh.</summary>
    Task WriteAsync(IReadOnlyList<ILogEvent> events, CancellationToken ct = default);
}

public class CassandraLogSink : ILogSink
{
    private const string InsertAuditByUser = "INSERT INTO audit_by_user (user_id, month, event_time, event_id, action_type, entity_type, entity_id, result, error_code, detail, ip) VALUES (?,?,?,?,?,?,?,?,?,?,?)";
    private const string InsertAuditByAction = "INSERT INTO audit_by_action (action_type, day, event_time, event_id, user_id, entity_type, entity_id, result, error_code, detail, ip) VALUES (?,?,?,?,?,?,?,?,?,?,?)";
    private const string InsertRoomStatus = "INSERT INTO room_status_history (room_id, month, changed_at, old_status, new_status, changed_by, note) VALUES (?,?,?,?,?,?,?)";
    private const string InsertStay = "INSERT INTO stay_log_by_day (checkin_date, checkin_time, booking_room_id, full_name, id_type, id_number, nationality, room_no, expected_checkout) VALUES (?,?,?,?,?,?,?,?,?)";
    private const string InsertSearch = "INSERT INTO search_log_by_day (day, searched_at, search_id, keyword, checkin, checkout, guests, result_count) VALUES (?,?,?,?,?,?,?,?)";

    private readonly CassandraStatements _stmts;

    public CassandraLogSink(CassandraStatements stmts) => _stmts = stmts;

    internal static LocalDate? Ld(DateOnly? d) => d is { } x ? new LocalDate(x.Year, x.Month, x.Day) : null;
    internal static LocalDate Ld(DateOnly d) => new(d.Year, d.Month, d.Day);

    public async Task WriteAsync(IReadOnlyList<ILogEvent> events, CancellationToken ct = default)
    {
        var session = await _stmts.SessionAsync();
        try
        {
            // Mỗi truy vấn một bảng → một sự kiện audit ghi 2 lệnh độc lập (executeAsync). KHÔNG dùng logged batch:
            // hai bảng khác partition nên logged batch đi qua batchlog + coordinator, tốn hơn mà không cần atomic chặt.
            var tasks = new List<Task>();
            foreach (var e in events)
            {
                switch (e)
                {
                    case AuditEvent a:
                        var s1 = (await _stmts.PrepareAsync(session, InsertAuditByUser)).Bind(a.UserId, a.Month, a.EventTime, a.EventId, a.ActionType, a.EntityType, a.EntityId, a.Result, a.ErrorCode, a.Detail, a.Ip);
                        var s2 = (await _stmts.PrepareAsync(session, InsertAuditByAction)).Bind(a.ActionType, Ld(a.Day), a.EventTime, a.EventId, a.UserId, a.EntityType, a.EntityId, a.Result, a.ErrorCode, a.Detail, a.Ip);
                        tasks.Add(session.ExecuteAsync(s1));
                        tasks.Add(session.ExecuteAsync(s2));
                        break;
                    case RoomStatusEvent r:
                        tasks.Add(session.ExecuteAsync((await _stmts.PrepareAsync(session, InsertRoomStatus)).Bind(r.RoomId, r.Month, r.ChangedAt, r.OldStatus, r.NewStatus, r.ChangedBy, r.Note)));
                        break;
                    case StayLogEvent s:
                        tasks.Add(session.ExecuteAsync((await _stmts.PrepareAsync(session, InsertStay)).Bind(Ld(s.CheckinDate), s.CheckinTime, s.BookingRoomId, s.FullName, s.IdType, s.IdNumber, s.Nationality, s.RoomNo, Ld(s.ExpectedCheckout))));
                        break;
                    case SearchLogEvent q:
                        tasks.Add(session.ExecuteAsync((await _stmts.PrepareAsync(session, InsertSearch)).Bind(Ld(q.Day), q.SearchedAt, q.SearchId, q.Keyword, Ld(q.Checkin), Ld(q.Checkout), q.Guests, q.ResultCount)));
                        break;
                }
            }
            await Task.WhenAll(tasks);
        }
        catch (Exception ex) when (LogSinkUnavailableException.Is(ex))
        {
            throw new LogSinkUnavailableException("Cassandra không khả dụng: " + ex.Message, ex);
        }
    }
}

/// <summary>
/// Worker đọc Channel, gom lô nhỏ, ghi qua ILogSink.
/// - Lỗi thường: thử lại lùi dần (1s, 5s, 15s) rồi BỎ lô.
/// - Cassandra tắt (LogSinkUnavailableException): giữ lô, ngủ ~30s rồi thử lại (hàng đợi tiếp tục đệm sự kiện mới, đầy mới bỏ).
/// - Không crash; log Warning tối đa 1 lần/phút.
/// </summary>
public class CassandraLogWorker : BackgroundService
{
    private readonly CassandraLogQueue _queue;
    private readonly ILogSink _sink;
    private readonly CassandraOptions _options;
    private readonly ILogger<CassandraLogWorker> _logger;
    private readonly ThrottledLog _canhBao = new();

    public long DaGhi;
    public long DaBo;

    public CassandraLogWorker(CassandraLogQueue queue, ILogSink sink, IOptions<CassandraOptions> options, ILogger<CassandraLogWorker> logger)
    {
        _queue = queue;
        _sink = sink;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled) return;
        var reader = _queue.Reader;
        try
        {
            while (await reader.WaitToReadAsync(stoppingToken))
            {
                var lo = new List<ILogEvent>();
                while (lo.Count < Math.Max(1, _options.BatchSize) && reader.TryRead(out var e)) lo.Add(e);
                if (lo.Count > 0) await XuLyLoAsync(lo, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    internal async Task XuLyLoAsync(List<ILogEvent> lo, CancellationToken ct)
    {
        var delays = _options.RetryDelaysSeconds ?? [];
        while (!ct.IsCancellationRequested)
        {
            Exception? loiCuoi = null;
            for (var lan = 0; lan <= delays.Length; lan++)
            {
                try
                {
                    await _sink.WriteAsync(lo, ct);
                    Interlocked.Add(ref DaGhi, lo.Count);
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    loiCuoi = ex;
                    if (lan < delays.Length) await Task.Delay(TimeSpan.FromSeconds(delays[lan]), ct);
                }
            }

            if (loiCuoi is not null && LogSinkUnavailableException.Is(loiCuoi))
            {
                // Cassandra tắt: giữ lô, ngủ rồi thử lại kết nối — không bỏ dữ liệu.
                Canh("Cassandra không khả dụng, worker ngủ {Giay}s rồi thử lại ({Loi})", _options.ReconnectDelaySeconds, loiCuoi.Message);
                await Task.Delay(TimeSpan.FromSeconds(_options.ReconnectDelaySeconds), ct);
                continue;
            }

            Interlocked.Add(ref DaBo, lo.Count);
            Canh("Bỏ {SoLuong} sự kiện nhật ký sau khi thử lại không thành công: {Loi}", lo.Count, loiCuoi?.Message);
            return;
        }
    }

    private void Canh(string mau, params object?[] args)
    {
        if (_canhBao.ChoPhep()) _logger.LogWarning(mau, args);
    }
}
