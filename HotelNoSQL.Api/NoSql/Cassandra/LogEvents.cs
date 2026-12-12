using System.Globalization;
using Cassandra;
using HotelNoSQL.Domain;

namespace HotelNoSQL.Api.NoSql.Cassandra;

// Sự kiện nhật ký gửi sang Cassandra (khớp db/cassandra/schema.cql). Thời gian là DateTimeOffset (UTC tuyệt đối);
// month/day tính theo GIỜ ĐỊA PHƯƠNG của máy chủ (đồng nhất với cách SQL lưu ThoiGian = DateTime.Now).

public interface ILogEvent { }

public record AuditEvent(string UserId, string Month, DateOnly Day, DateTimeOffset EventTime, TimeUuid EventId,
    string ActionType, string? EntityType, string? EntityId, string Result, string? ErrorCode, string? Detail, string? Ip) : ILogEvent;

public record RoomStatusEvent(string RoomId, string Month, DateTimeOffset ChangedAt, string OldStatus, string NewStatus, string? ChangedBy, string? Note) : ILogEvent;

public record StayLogEvent(DateOnly CheckinDate, DateTimeOffset CheckinTime, string BookingRoomId, string FullName, string? IdType, string? IdNumber,
    string? Nationality, string RoomNo, DateOnly? ExpectedCheckout) : ILogEvent;

public record SearchLogEvent(DateOnly Day, DateTimeOffset SearchedAt, Guid SearchId, string? Keyword, DateOnly? Checkin, DateOnly? Checkout, int? Guests, int ResultCount) : ILogEvent;

/// <summary>Ánh xạ thuần (không phụ thuộc Cassandra thật) từ entity SQL sang sự kiện — dễ unit test.</summary>
public static class LogMapper
{
    public const int DoDaiChiTietToiDa = 2000;

    /// <summary>ThoiGian trong SQL là giờ địa phương (Kind Unspecified/Local); cắt về mili-giây để khớp độ chính xác của Cassandra timestamp.</summary>
    public static DateTimeOffset ToOffset(DateTime t)
    {
        var utc = t.Kind == DateTimeKind.Utc ? t : new DateTimeOffset(DateTime.SpecifyKind(t, DateTimeKind.Local)).UtcDateTime;
        return new DateTimeOffset(new DateTime(utc.Ticks - utc.Ticks % TimeSpan.TicksPerMillisecond, DateTimeKind.Utc));
    }

    public static string Month(DateTimeOffset t) => t.ToLocalTime().ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public static DateOnly Day(DateTimeOffset t) => DateOnly.FromDateTime(t.ToLocalTime().DateTime);

    /// <summary>
    /// event_id xác định (deterministic) từ thời điểm + MaNhatKy: ghi trực tiếp và backfill ra CÙNG khóa → chạy lại không trùng dòng.
    /// node = 6 byte thấp của MaNhatKy, clock = 2 byte cao.
    /// </summary>
    public static TimeUuid EventId(DateTimeOffset time, long maNhatKy)
    {
        var b = BitConverter.GetBytes(maNhatKy);
        return TimeUuid.NewId(b[..6], b[6..8], time);
    }

    /// <summary>"Loai:Ma" → (Loai, Ma); không có dấu ':' thì entity_type = toàn bộ, entity_id = null.</summary>
    public static (string? Type, string? Id) TachDoiTuong(string? doiTuong)
    {
        if (string.IsNullOrWhiteSpace(doiTuong)) return (null, null);
        var i = doiTuong.IndexOf(':');
        return i > 0 && i < doiTuong.Length - 1 ? (doiTuong[..i], doiTuong[(i + 1)..]) : (doiTuong, null);
    }

    public static AuditEvent FromNhatKy(NhatKyThaoTac nk)
    {
        var t = ToOffset(nk.ThoiGian);
        var (type, id) = TachDoiTuong(nk.DoiTuongTacDong);
        var detail = nk.ChiTiet is { Length: > DoDaiChiTietToiDa } d ? d[..DoDaiChiTietToiDa] : nk.ChiTiet;
        return new AuditEvent(nk.MaTaiKhoan, Month(t), Day(t), t, EventId(t, nk.MaNhatKy), nk.HanhDong, type, id,
            nk.KetQua, nk.MaLoi, detail, nk.DiaChiIP);
    }

    public static RoomStatusEvent FromLichSu(LichSuTinhTrangPhong ls)
    {
        var t = ToOffset(ls.ThoiGian);
        return new RoomStatusEvent(ls.MaPhong, Month(t), t, ls.TuTinhTrang.ToString(), ls.DenTinhTrang.ToString(), ls.MaTaiKhoan, ls.LyDo);
    }

    /// <summary>Che số giấy tờ: chỉ giữ 3 ký tự cuối, phần trước thay bằng '*'.</summary>
    public static string? MaskIdNumber(string? id)
    {
        if (string.IsNullOrEmpty(id)) return id;
        return id.Length <= 3 ? new string('*', id.Length) : new string('*', id.Length - 3) + id[^3..];
    }
}

public record SearchLogRow(DateTimeOffset SearchedAt, Guid SearchId, string? Keyword, DateOnly? Checkin, DateOnly? Checkout, int? Guests, int ResultCount);

public record SearchPattern(DateOnly? Checkin, DateOnly? Checkout, int? Guests, int Count);

public record SearchLogSummary(DateOnly Day, int TotalSearches, int NoResultSearches, List<SearchPattern> TopPatterns, Dictionary<int, int> ByHour);

public static class SearchLogAggregator
{
    /// <summary>Tổng hợp phía ứng dụng (Cassandra không có GROUP BY phức tạp — chủ ý, đọc 1 partition theo ngày rồi gom trong bộ nhớ).</summary>
    public static SearchLogSummary Summarize(DateOnly day, IEnumerable<SearchLogRow> rows, int top = 5)
    {
        var ds = rows.ToList();
        var byHour = Enumerable.Range(0, 24).ToDictionary(h => h, _ => 0);
        foreach (var r in ds) byHour[r.SearchedAt.ToLocalTime().Hour]++;
        var patterns = ds.GroupBy(r => (r.Checkin, r.Checkout, r.Guests))
            .Select(g => new SearchPattern(g.Key.Checkin, g.Key.Checkout, g.Key.Guests, g.Count()))
            .OrderByDescending(p => p.Count).ThenBy(p => p.Checkin).Take(top).ToList();
        return new SearchLogSummary(day, ds.Count, ds.Count(r => r.ResultCount == 0), patterns, byHour);
    }
}
