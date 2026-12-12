using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.NoSql.Mongo;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

// Các controller dùng MongoDB (đánh giá, hồ sơ loại phòng, FAQ, nhật ký ca). Mongo tắt → 503, không ảnh hưởng controller khác.

[ApiController]
[Route("api/v1")]
public class ReviewsController : ControllerBase
{
    private readonly IReviewService _service;

    public ReviewsController(IReviewService service) => _service = service;

    [HttpPost("reviews")]
    [Authorize(Roles = "KHACH_HANG")]
    public async Task<IActionResult> Create([FromBody] CreateReviewRequest request)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<ReviewDto>.Ok(await _service.CreateAsync(request, CurrentUser.From(User))));

    [HttpGet("room-types/{maLoai}/reviews")]
    [AllowAnonymous]
    public async Task<IActionResult> List(string maLoai, [FromQuery] int? minRating, [FromQuery] string? sort = "newest", [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
        => Ok(ApiResponse<ReviewPageDto>.Ok(await _service.ListByRoomTypeAsync(maLoai, minRating, sort, page, pageSize)));

    [HttpGet("room-types/{maLoai}/reviews/stats")]
    [AllowAnonymous]
    public async Task<IActionResult> Stats(string maLoai)
        => Ok(ApiResponse<ReviewStatsDto>.Ok(await _service.StatsAsync(maLoai)));

    // Quản trị: liệt kê MỌI đánh giá (kể cả đã ẩn, dữ liệu mẫu).
    [HttpGet("reviews")]
    [HasPermission(Permissions.DuyetNghiepVu)]
    public async Task<IActionResult> ListAdmin([FromQuery] string? status, [FromQuery] string? roomTypeId, [FromQuery] int? minRating, [FromQuery] int? maxRating,
        [FromQuery] string? q, [FromQuery] string? sort = "newest", [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(ApiResponse<ReviewAdminPageDto>.Ok(await _service.ListAdminAsync(status, roomTypeId, minRating, maxRating, q, sort, page, pageSize)));

    [HttpGet("reviews/stats/overview")]
    [HasPermission(Permissions.XemBaoCao)]
    public async Task<IActionResult> Overview()
        => Ok(ApiResponse<List<RoomTypeRatingDto>>.Ok(await _service.OverviewAsync()));

    [HttpGet("reviews/mine")]
    [Authorize(Roles = "KHACH_HANG")]
    public async Task<IActionResult> Mine()
        => Ok(ApiResponse<List<ReviewDto>>.Ok(await _service.MineAsync(CurrentUser.From(User))));

    [HttpPut("reviews/{id}")]
    [Authorize(Roles = "KHACH_HANG")]
    public async Task<IActionResult> Update(string id, [FromBody] UpdateReviewRequest request)
        => Ok(ApiResponse<ReviewDto>.Ok(await _service.UpdateAsync(id, request, CurrentUser.From(User))));

    [HttpPatch("reviews/{id}/status")]
    [HasPermission(Permissions.DuyetNghiepVu)]
    public async Task<IActionResult> SetStatus(string id, [FromBody] ReviewStatusRequest request)
        => Ok(ApiResponse<ReviewDto>.Ok(await _service.SetStatusAsync(id, request, CurrentUser.From(User))));

    [HttpDelete("reviews/{id}")]
    [HasPermission(Permissions.DuyetNghiepVu, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> Delete(string id)
    {
        await _service.DeleteAsync(id, CurrentUser.From(User));
        return NoContent();
    }
}

[ApiController]
[Route("api/v1/room-types")]
public class RoomTypeProfilesController : ControllerBase
{
    private readonly IProfileService _service;

    public RoomTypeProfilesController(IProfileService service) => _service = service;

    [HttpGet("{maLoai}/profile")]
    [AllowAnonymous]
    public async Task<IActionResult> Get(string maLoai) => Ok(ApiResponse<ProfileDto>.Ok(await _service.GetAsync(maLoai)));

    [HttpPut("{maLoai}/profile")]
    [HasPermission(Permissions.QuanLyPhong)]
    public async Task<IActionResult> Put(string maLoai, [FromBody] ProfileRequest request)
        => Ok(ApiResponse<ProfileDto>.Ok(await _service.UpsertAsync(maLoai, request)));

    [HttpGet("profiles/search")]
    [AllowAnonymous]
    public async Task<IActionResult> Search([FromQuery] string? amenity, [FromQuery] string? view)
        => Ok(ApiResponse<List<ProfileDto>>.Ok(await _service.SearchAsync(amenity, view)));
}

[ApiController]
[Route("api/v1/faqs")]
public class FaqsController : ControllerBase
{
    private readonly IFaqService _service;

    public FaqsController(IFaqService service) => _service = service;

    [HttpGet("search")]
    [AllowAnonymous]
    public async Task<IActionResult> Search([FromQuery] string? q)
        => Ok(ApiResponse<List<FaqDto>>.Ok(await _service.SearchAsync(q)));

    // Quản trị: liệt kê cả FAQ đang ẩn (isActive=false) khi includeInactive=true.
    [HttpGet("admin")]
    [HasPermission(Permissions.QuanTriHeThong)]
    public async Task<IActionResult> ListAdmin([FromQuery] string? category, [FromQuery] string? q, [FromQuery] bool includeInactive = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(ApiResponse<FaqPageDto>.Ok(await _service.ListAdminAsync(category, q, includeInactive, page, pageSize)));

    [HttpPost]
    [HasPermission(Permissions.QuanTriHeThong)]
    public async Task<IActionResult> Create([FromBody] FaqRequest request)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<FaqDto>.Ok(await _service.CreateAsync(request)));

    [HttpPut("{id}")]
    [HasPermission(Permissions.QuanTriHeThong)]
    public async Task<IActionResult> Update(string id, [FromBody] FaqRequest request)
        => Ok(ApiResponse<FaqDto>.Ok(await _service.UpdateAsync(id, request)));

    [HttpDelete("{id}")]
    [HasPermission(Permissions.QuanTriHeThong)]
    public async Task<IActionResult> Delete(string id)
    {
        await _service.DeleteAsync(id);
        return NoContent();
    }

    [HttpPost("import-from-sql")]
    [HasPermission(Permissions.QuanTriHeThong)]
    public async Task<IActionResult> ImportFromSql()
        => Ok(ApiResponse<FaqImportResultDto>.Ok(await _service.ImportFromSqlAsync()));
}

[ApiController]
[Route("api/v1/shift-logs")]
[HasPermission(Permissions.ThaoTacLeTan, Permissions.DuyetNghiepVu)]
public class ShiftLogsController : ControllerBase
{
    private readonly IShiftLogService _service;

    public ShiftLogsController(IShiftLogService service) => _service = service;

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ShiftLogRequest request)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<ShiftLogDto>.Ok(await _service.CreateAsync(request, CurrentUser.From(User))));

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? from, [FromQuery] string? to, [FromQuery] string? shift, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
        => Ok(ApiResponse<ShiftLogPageDto>.Ok(await _service.ListAsync(from, to, shift, page, pageSize)));

    [HttpGet("stats")]
    public async Task<IActionResult> Stats([FromQuery] string? from, [FromQuery] string? to)
        => Ok(ApiResponse<ShiftLogStats>.Ok(await _service.StatsAsync(from, to)));

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id) => Ok(ApiResponse<ShiftLogDto>.Ok(await _service.GetAsync(id)));

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, [FromBody] ShiftLogRequest request)
        => Ok(ApiResponse<ShiftLogDto>.Ok(await _service.UpdateAsync(id, request)));

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        await _service.DeleteAsync(id);
        return NoContent();
    }
}
