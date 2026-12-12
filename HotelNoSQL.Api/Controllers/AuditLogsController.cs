using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Api.DTOs.Audit;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/audit-logs")]
[HasPermission(Permissions.XemNhatKy)]
public class AuditLogsController : ControllerBase
{
    private readonly IAuditLogService _auditLogService;

    public AuditLogsController(IAuditLogService auditLogService) => _auditLogService = auditLogService;

    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] AuditLogQuery query)
    {
        var (items, total) = await _auditLogService.SearchAsync(query);
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 200);
        var meta = new { page, pageSize, totalItems = total, totalPages = (int)Math.Ceiling(total / (double)pageSize) };
        return Ok(ApiResponse<List<AuditLogDto>>.Ok(items, meta));
    }
}
