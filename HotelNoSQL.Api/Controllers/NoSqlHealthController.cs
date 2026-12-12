using HotelNoSQL.Api.NoSql;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

// SystemController có [HasPermission] ở cấp class nên tách controller riêng để cho phép truy cập ẩn danh (demo).
[ApiController]
[AllowAnonymous]
[Route("api/system/nosql-health")]
public class NoSqlHealthController : ControllerBase
{
    private readonly INoSqlHealth _health;

    public NoSqlHealthController(INoSqlHealth health) => _health = health;

    // Luôn trả 200 kể cả khi có DB down để xem được trạng thái.
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(await _health.CheckAllAsync(ct));
}
