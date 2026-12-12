using HotelNoSQL.Api.Auditing;
using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.NoSql;
using HotelNoSQL.Domain;
using HotelNoSQL.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

// Giám sát Redis cho màn hình quản trị. Tách khỏi SystemController vì controller đó gắn [HasPermission(QuanTriHeThong)] ở cấp class.
[ApiController]
[Route("api/v1/system/redis")]
public class RedisAdminController : ControllerBase
{
    private readonly RedisOverviewService _service;
    private readonly IAuditTrail _audit;
    private readonly HotelNoSQLDbContext _db;

    public RedisAdminController(RedisOverviewService service, IAuditTrail audit, HotelNoSQLDbContext db)
    {
        _service = service;
        _audit = audit;
        _db = db;
    }

    // Redis tắt vẫn trả 200 với up=false.
    [HttpGet("overview")]
    [HasPermission(Permissions.XemBaoCao, Permissions.QuanTriHeThong)]
    public async Task<IActionResult> Overview() => Ok(ApiResponse<RedisOverviewDto>.Ok(await _service.GetOverviewAsync()));

    [HttpPost("login-locks/{user}/unlock")]
    [HasPermission(Permissions.QuanTriHeThong)]
    public async Task<IActionResult> Unlock(string user)
    {
        var daMo = await _service.UnlockAsync(user);
        // Ghi nhật ký thao tác (mẫu: _audit.Ghi + SaveChanges để interceptor lưu NhatKyThaoTac).
        _audit.Ghi("MO_KHOA_DANG_NHAP_REDIS", $"TaiKhoan:{user.Trim()}", $"daMoKhoa={daMo}");
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { user = user.Trim(), unlocked = daMo }));
    }
}
