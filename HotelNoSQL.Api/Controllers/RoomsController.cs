using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Domain;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Rooms;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/rooms")]
[Authorize]
public class RoomsController : ControllerBase
{
    private readonly IRoomService _roomService;

    public RoomsController(IRoomService roomService)
    {
        _roomService = roomService;
    }

    [HttpGet]
    [HasPermission(Permissions.XemPhong)]
    public async Task<IActionResult> GetAll()
    {
        var result = await _roomService.GetAllAsync();
        return Ok(ApiResponse<List<RoomDto>>.Ok(result));
    }

    [HttpGet("catalog")]
    [HasPermission(Permissions.XemPhong, Permissions.QuanLyPhong)]
    public async Task<IActionResult> Catalog([FromQuery] RoomCatalogQuery query)
        => Ok(ApiResponse<RoomCatalogDto>.Ok(await _roomService.GetCatalogAsync(query)));

    [HttpPost("bulk")]
    [HasPermission(Permissions.QuanLyPhong)]
    public async Task<IActionResult> CreateBulk([FromBody] BulkRoomRequest request)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<BulkRoomResultDto>.Ok(await _roomService.CreateBulkAsync(request)));

    [HttpGet("{id}/detail")]
    [HasPermission(Permissions.XemPhong)]
    public async Task<IActionResult> Detail(string id)
        => Ok(ApiResponse<RoomDetailDto>.Ok(await _roomService.GetDetailAsync(id)));

    [HttpPost]
    [HasPermission(Permissions.QuanLyPhong)]
    public async Task<IActionResult> Create([FromBody] RoomRequest request)
    {
        var result = await _roomService.CreateAsync(request);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<RoomDto>.Ok(result));
    }

    [HttpPut("{id}")]
    [HasPermission(Permissions.QuanLyPhong)]
    public async Task<IActionResult> Update(string id, [FromBody] RoomRequest request)
    {
        var result = await _roomService.UpdateAsync(id, request, CurrentUser.From(User).TenDN);
        return Ok(ApiResponse<RoomDto>.Ok(result));
    }

    [HttpDelete("{id}")]
    [HasPermission(Permissions.QuanLyPhong)]
    public async Task<IActionResult> Delete(string id)
    {
        await _roomService.DeleteAsync(id);
        return NoContent();
    }

    [HttpPatch("{id}/status")]
    [HasPermission(Permissions.DoiTinhTrangPhong)]
    public async Task<IActionResult> UpdateStatus(string id, [FromBody] RoomStatusRequest request)
    {
        var result = await _roomService.UpdateStatusAsync(id, request.TinhTrang, request.GhiChu, CurrentUser.From(User).TenDN, request.TinhTrangCu);
        return Ok(ApiResponse<RoomDto>.Ok(result));
    }
}
