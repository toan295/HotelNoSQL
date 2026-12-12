using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Domain;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Guests;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/guests")]
[HasPermission(Permissions.XemKhachHang)]
public class GuestsController : ControllerBase
{
    private readonly IGuestService _guestService;

    public GuestsController(IGuestService guestService)
    {
        _guestService = guestService;
    }

    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? q, [FromQuery] string? loc, [FromQuery] string? sapXep, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var (items, total) = await _guestService.SearchAsync(q, page, pageSize, loc, sapXep);
        var meta = new { page, pageSize, totalItems = total, totalPages = (int)Math.Ceiling(total / (double)pageSize) };
        return Ok(ApiResponse<List<GuestDto>>.Ok(items, meta));
    }

    [HttpPost("check-duplicate")]
    public async Task<IActionResult> CheckDuplicate([FromBody] GuestRequest request, [FromQuery] string? loaiTru)
        => Ok(ApiResponse<List<GuestDuplicateDto>>.Ok(await _guestService.TimNghiTrungAsync(request, loaiTru)));

    [HttpGet("{maKhach}")]
    public async Task<IActionResult> GetById(string maKhach)
    {
        var result = await _guestService.GetDetailAsync(maKhach);
        return Ok(ApiResponse<GuestDetailDto>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.ThaoTacLeTan, Permissions.DuyetNghiepVu)]
    public async Task<IActionResult> Create([FromBody] GuestRequest request)
    {
        var result = await _guestService.CreateAsync(request);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<GuestDto>.Ok(result));
    }

    [HttpPut("{maKhach}")]
    public async Task<IActionResult> Update(string maKhach, [FromBody] GuestRequest request)
    {
        var result = await _guestService.UpdateAsync(maKhach, request);
        return Ok(ApiResponse<GuestDto>.Ok(result));
    }
}
