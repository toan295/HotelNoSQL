using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Domain;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Media;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/media/rooms")]
public class MediaController : ControllerBase
{
    private readonly IRoomImageService _roomImageService;

    public MediaController(IRoomImageService roomImageService)
    {
        _roomImageService = roomImageService;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult GetAll()
        => Ok(ApiResponse<List<RoomImageDto>>.Ok(_roomImageService.GetAll()));

    [HttpPut("{slot}")]
    [HasPermission(Permissions.QuanLyPhong)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> Upload(string slot, IFormFile? file)
        => Ok(ApiResponse<RoomImageDto>.Ok(await _roomImageService.SaveAsync(slot, file)));

    [HttpDelete("{slot}")]
    [HasPermission(Permissions.QuanLyPhong)]
    public async Task<IActionResult> Delete(string slot)
    {
        await _roomImageService.DeleteAsync(slot);
        return NoContent();
    }
}
