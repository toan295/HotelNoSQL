using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Domain;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/bookings")]
[Authorize]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;
    private readonly ICheckInService _checkInService;

    private readonly HotelNoSQL.Api.NoSql.IHotelRedis _redis;

    public BookingsController(IBookingService bookingService, ICheckInService checkInService, HotelNoSQL.Api.NoSql.IHotelRedis redis)
    {
        _bookingService = bookingService;
        _checkInService = checkInService;
        _redis = redis;
    }

    // Demo giữ phòng Redis: còn bao nhiêu giây trước khi phiếu chưa cọc bị tự hủy.
    [HttpGet("{maPhieuDat}/hold")]
    [HasPermission(Permissions.XemDatPhong, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> GetHold(string maPhieuDat)
    {
        await _bookingService.GetByIdAsync(maPhieuDat, CurrentUser.From(User)); // 404 / kiểm quyền sở hữu như GetById
        var ttl = await _redis.GetHoldTtlAsync(maPhieuDat);
        var holding = ttl is not null && ttl > TimeSpan.Zero;
        return Ok(ApiResponse<object>.Ok(new
        {
            maPhieuDat,
            holding,
            secondsLeft = holding ? (int)Math.Ceiling(ttl!.Value.TotalSeconds) : 0,
            expiresAt = holding ? DateTimeOffset.Now.Add(ttl!.Value) : (DateTimeOffset?)null
        }));
    }

    [HttpPost]
    [HasPermission(Permissions.ThaoTacLeTan, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> Create([FromBody] CreateBookingRequest request)
    {
        var result = await _bookingService.CreateAsync(request, CurrentUser.From(User));
        return StatusCode(StatusCodes.Status201Created, ApiResponse<BookingDto>.Ok(result));
    }

    [HttpGet]
    [HasPermission(Permissions.XemDatPhong)]
    public async Task<IActionResult> Search([FromQuery] BookingListQuery query)
    {
        var (items, total) = await _bookingService.SearchAsync(query);
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var meta = new { page, pageSize, totalItems = total, totalPages = (int)Math.Ceiling(total / (double)pageSize) };
        return Ok(ApiResponse<List<BookingSummaryDto>>.Ok(items, meta));
    }

    [HttpGet("me")]
    [Authorize(Roles = "KHACH_HANG")]
    public async Task<IActionResult> GetMine()
    {
        var result = await _bookingService.GetMineAsync(CurrentUser.From(User).MaKhach);
        return Ok(ApiResponse<List<BookingSummaryDto>>.Ok(result));
    }

    [HttpGet("{maPhieuDat}")]
    [HasPermission(Permissions.XemDatPhong, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> GetById(string maPhieuDat)
    {
        var result = await _bookingService.GetByIdAsync(maPhieuDat, CurrentUser.From(User));
        return Ok(ApiResponse<BookingDto>.Ok(result));
    }

    [HttpGet("{maPhieuDat}/overview")]
    [HasPermission(Permissions.XemDatPhong)]
    public async Task<IActionResult> Overview(string maPhieuDat)
        => Ok(ApiResponse<BookingOverviewDto>.Ok(await _bookingService.GetOverviewAsync(maPhieuDat, CurrentUser.From(User))));

    [HttpPost("{maPhieuDat}/confirm-deposit")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> ConfirmDeposit(string maPhieuDat)
    {
        var result = await _bookingService.ConfirmDepositAsync(maPhieuDat, CurrentUser.From(User));
        return Ok(ApiResponse<BookingDto>.Ok(result));
    }

    [HttpPut("{maPhieuDat}")]
    [HasPermission(Permissions.ThaoTacLeTan, Permissions.DuyetNghiepVu)]
    public async Task<IActionResult> Update(string maPhieuDat, [FromBody] UpdateBookingRequest request)
    {
        var result = await _bookingService.UpdateAsync(maPhieuDat, request, CurrentUser.From(User));
        return Ok(ApiResponse<BookingDto>.Ok(result));
    }

    [HttpPost("{maPhieuDat}/preview-update")]
    [HasPermission(Permissions.ThaoTacLeTan, Permissions.DuyetNghiepVu)]
    public async Task<IActionResult> PreviewUpdate(string maPhieuDat, [FromBody] UpdateBookingRequest request)
        => Ok(ApiResponse<BookingChangePreviewDto>.Ok(await _bookingService.PreviewUpdateAsync(maPhieuDat, request, CurrentUser.From(User))));

    [HttpGet("{maPhieuDat}/swap-rooms")]
    [HasPermission(Permissions.ThaoTacLeTan, Permissions.DuyetNghiepVu)]
    public async Task<IActionResult> SwapRooms(string maPhieuDat, [FromQuery] string maPhongCu, [FromQuery] DateOnly? nhan, [FromQuery] DateOnly? tra)
        => Ok(ApiResponse<List<VacantRoomDto>>.Ok(await _bookingService.GetSwapRoomsAsync(maPhieuDat, maPhongCu, nhan, tra)));

    [HttpPost("{maPhieuDat}/cancel")]
    [HasPermission(Permissions.ThaoTacLeTan, Permissions.DuyetNghiepVu, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> Cancel(string maPhieuDat, [FromBody] CancelBookingRequest? request)
    {
        var result = await _bookingService.CancelAsync(maPhieuDat, request ?? new CancelBookingRequest(), CurrentUser.From(User));
        return Ok(ApiResponse<CancelBookingResultDto>.Ok(result));
    }

    [HttpPost("{maPhieuDat}/no-show")]
    [HasPermission(Permissions.ThaoTacLeTan, Permissions.DuyetNghiepVu)]
    public async Task<IActionResult> NoShow(string maPhieuDat, [FromBody] NoShowRequest? request)
    {
        var result = await _bookingService.MarkNoShowAsync(maPhieuDat, request ?? new NoShowRequest(), CurrentUser.From(User));
        return Ok(ApiResponse<BookingDto>.Ok(result));
    }

    [HttpPost("quote")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> Quote([FromBody] CreateBookingRequest request)
        => Ok(ApiResponse<BookingQuoteDto>.Ok(await _bookingService.QuoteAsync(request)));

    [HttpGet("{maPhieuDat}/guests")]
    [HasPermission(Permissions.XemDatPhong, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> Companions(string maPhieuDat)
        => Ok(ApiResponse<List<CompanionDto>>.Ok(await _bookingService.GetCompanionsAsync(maPhieuDat, CurrentUser.From(User))));

    [HttpPost("{maPhieuDat}/guests")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> AddCompanion(string maPhieuDat, [FromBody] AddCompanionRequest request)
    {
        var result = await _bookingService.AddCompanionAsync(maPhieuDat, request, CurrentUser.From(User));
        return StatusCode(StatusCodes.Status201Created, ApiResponse<CompanionDto>.Ok(result));
    }

    [HttpDelete("{maPhieuDat}/guests/{maKhachDiCung:int}")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> RemoveCompanion(string maPhieuDat, int maKhachDiCung)
    {
        await _bookingService.RemoveCompanionAsync(maPhieuDat, maKhachDiCung, CurrentUser.From(User));
        return NoContent();
    }

    [HttpGet("{maPhieuDat}/check-in-info")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> CheckInInfo(string maPhieuDat)
        => Ok(ApiResponse<CheckInInfoDto>.Ok(await _checkInService.LayThongTinNhanPhongAsync(maPhieuDat)));

    [HttpPost("{maPhieuDat}/check-in")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> CheckIn(string maPhieuDat, [FromBody] BookingCheckInRequest request)
    {
        var result = await _checkInService.CheckInBookingAsync(maPhieuDat, request);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<CheckInResultDto>.Ok(result));
    }
}
