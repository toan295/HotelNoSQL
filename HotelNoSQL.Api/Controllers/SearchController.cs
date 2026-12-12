using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.NoSql.Search;
using HotelNoSQL.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

// Tìm kiếm full-text bằng Elasticsearch; ES tắt → tự fallback SQL (trường "engine" cho biết nguồn). Không trả 503 cho tìm kiếm.
[ApiController]
[Route("api/v1/search")]
public class SearchController : ControllerBase
{
    private readonly ISearchService _service;

    public SearchController(ISearchService service) => _service = service;

    [HttpGet("guests")]
    [HasPermission(Permissions.XemKhachHang)] // cùng quyền với GuestsController.Search
    public async Task<IActionResult> Guests([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(ApiResponse<SearchPageResult<GuestHit>>.Ok(await _service.SearchGuestsAsync(q, page, pageSize)));

    [HttpGet("room-types")]
    [AllowAnonymous] // danh mục loại phòng vốn công khai
    public async Task<IActionResult> RoomTypes([FromQuery] string? q, [FromQuery] long? minPrice, [FromQuery] long? maxPrice,
        [FromQuery] string[]? amenity, [FromQuery] int? guests, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(ApiResponse<SearchPageResult<RoomTypeHit>>.Ok(
            await _service.SearchRoomTypesAsync(RoomTypeFilter.Tao(q, amenity, minPrice, maxPrice, guests), page, pageSize)));

    [HttpGet("suggest")]
    [AllowAnonymous]
    public async Task<IActionResult> Suggest([FromQuery] string type = "roomtypes", [FromQuery] string? q = null, [FromQuery] int size = 8)
    {
        type = (type ?? "").ToLowerInvariant();
        if (type is not ("guests" or "roomtypes"))
            throw new ApiException(400, "LOAI_KHONG_HOP_LE", "type chỉ nhận guests hoặc roomtypes.", "type");
        // Gợi ý khách chứa dữ liệu cá nhân → cần quyền như tìm khách; gợi ý loại phòng công khai.
        if (type == "guests")
        {
            var auth = await HttpContext.RequestServices.GetRequiredService<IAuthorizationService>()
                .AuthorizeAsync(User, null, new PermissionRequirement([Permissions.XemKhachHang], []));
            if (!auth.Succeeded)
                throw User.Identity?.IsAuthenticated == true
                    ? new ApiException(403, "KHONG_CO_QUYEN", "Bạn không có quyền thực hiện thao tác này.")
                    : new ApiException(401, "CHUA_DANG_NHAP", "Bạn cần đăng nhập để thực hiện thao tác này.");
        }
        return Ok(ApiResponse<SuggestResult>.Ok(await _service.SuggestAsync(type, q, size)));
    }

    [HttpPost("reindex")]
    [HasPermission(Permissions.QuanTriHeThong)]
    public async Task<IActionResult> Reindex([FromQuery] string type = "all")
        => Ok(ApiResponse<ReindexResultDto>.Ok(await _service.ReindexAsync(type)));

    [HttpGet("status")]
    [HasPermission(Permissions.QuanTriHeThong, Permissions.XemBaoCao)]
    public async Task<IActionResult> Status() => Ok(ApiResponse<SearchStatusDto>.Ok(await _service.StatusAsync()));
}
