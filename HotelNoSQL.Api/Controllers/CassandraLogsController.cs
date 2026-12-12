using System.Globalization;
using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.NoSql.Cassandra;
using HotelNoSQL.Domain;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

// Các endpoint ĐỌC nhật ký từ Cassandra. Cassandra tắt → 503 CASSANDRA_KHONG_KHA_DUNG, không ảnh hưởng controller khác.
[ApiController]
public class CassandraLogsController : ControllerBase
{
    private readonly ILogReader _reader;

    public CassandraLogsController(ILogReader reader) => _reader = reader;

    private static string Thang(string? month)
        => DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? month!
            : throw new ApiException(400, "THANG_KHONG_HOP_LE", "month phải có dạng yyyy-MM.", "month");

    private static DateOnly Ngay(string? s, string truong)
        => DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : throw new ApiException(400, "NGAY_KHONG_HOP_LE", $"{truong} phải có dạng yyyy-MM-dd.", truong);

    [HttpGet("api/v1/audit-logs/nosql/by-user")]
    [HasPermission(Permissions.XemNhatKy)]
    public async Task<IActionResult> ByUser([FromQuery] string? user, [FromQuery] string? month, [FromQuery] int limit = 50, [FromQuery] string? pageState = null)
    {
        if (string.IsNullOrWhiteSpace(user)) throw new ApiException(400, "THIEU_USER", "Cần nhập user.", "user");
        var kq = await _reader.AuditByUserAsync(user.Trim(), Thang(month), limit, pageState);
        return Ok(ApiResponse<List<AuditLogRow>>.Ok(kq.Items, new { nextPageState = kq.NextPageState, count = kq.Items.Count }));
    }

    [HttpGet("api/v1/audit-logs/nosql/by-action")]
    [HasPermission(Permissions.XemNhatKy)]
    public async Task<IActionResult> ByAction([FromQuery] string? action, [FromQuery] string? day, [FromQuery] int limit = 50, [FromQuery] string? pageState = null)
    {
        if (string.IsNullOrWhiteSpace(action)) throw new ApiException(400, "THIEU_ACTION", "Cần nhập action.", "action");
        var kq = await _reader.AuditByActionAsync(action.Trim(), Ngay(day, "day"), limit, pageState);
        return Ok(ApiResponse<List<AuditLogRow>>.Ok(kq.Items, new { nextPageState = kq.NextPageState, count = kq.Items.Count }));
    }

    [HttpGet("api/v1/rooms/{maPhong}/status-history/nosql")]
    [HasPermission(Permissions.XemNhatKy)]
    public async Task<IActionResult> RoomHistory(string maPhong, [FromQuery] string? month)
        => Ok(ApiResponse<List<RoomStatusRow>>.Ok(await _reader.RoomHistoryAsync(maPhong, Thang(month))));

    // Nhật ký lưu trú: quyền XemLuuTru (lễ tân và quản lý đều có). Số giấy tờ được che, chỉ hiện 3 ký tự cuối.
    [HttpGet("api/v1/stays/log")]
    [HasPermission(Permissions.XemLuuTru)]
    public async Task<IActionResult> StayLog([FromQuery] string? date)
    {
        var rows = await _reader.StayLogAsync(Ngay(date, "date"));
        return Ok(ApiResponse<List<StayLogRow>>.Ok(rows.Select(r => r with { IdNumber = LogMapper.MaskIdNumber(r.IdNumber) }).ToList()));
    }

    [HttpGet("api/v1/reports/search-log")]
    [HasPermission(Permissions.XemBaoCao)]
    public async Task<IActionResult> SearchLog([FromQuery] string? day)
        => Ok(ApiResponse<SearchLogSummary>.Ok(await _reader.SearchSummaryAsync(Ngay(day, "day"))));

    [HttpPost("api/v1/audit-logs/nosql/backfill")]
    [HasPermission(Permissions.QuanTriHeThong)]
    public async Task<IActionResult> Backfill([FromQuery] string? from, [FromQuery] string? to)
        => Ok(ApiResponse<BackfillResult>.Ok(await _reader.BackfillAsync(Ngay(from, "from"), Ngay(to, "to"))));
}
