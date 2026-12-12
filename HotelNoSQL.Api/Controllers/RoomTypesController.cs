using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Domain;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.RoomTypes;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/room-types")]
public class RoomTypesController : ControllerBase
{
    private readonly IRoomTypeService _roomTypeService;

    private readonly HotelNoSQL.Api.NoSql.AvailabilityCacheInfo _cacheInfo;

    public RoomTypesController(IRoomTypeService roomTypeService, HotelNoSQL.Api.NoSql.AvailabilityCacheInfo cacheInfo)
    {
        _roomTypeService = roomTypeService;
        _cacheInfo = cacheInfo;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAll()
    {
        var result = await _roomTypeService.GetAllAsync();
        return Ok(ApiResponse<List<RoomTypeDto>>.Ok(result));
    }

    [HttpGet("catalog")]
    [HasPermission(Permissions.XemPhong, Permissions.QuanLyPhong)]
    public async Task<IActionResult> Catalog()
        => Ok(ApiResponse<List<RoomTypeCatalogDto>>.Ok(await _roomTypeService.GetCatalogAsync()));

    [HttpGet("availability")]
    [AllowAnonymous]
    public async Task<IActionResult> GetAvailability([FromQuery] DateOnly checkin, [FromQuery] DateOnly checkout, [FromQuery] int guests = 1)
    {
        var result = await _roomTypeService.GetAvailabilityAsync(checkin, checkout, guests);
        Response.Headers["X-Cache"] = _cacheInfo.Hit ? "HIT" : "MISS"; // demo cache Redis
        return Ok(ApiResponse<List<RoomTypeAvailabilityDto>>.Ok(result));
    }

    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(string id)
    {
        var result = await _roomTypeService.GetByIdAsync(id);
        return Ok(ApiResponse<RoomTypeDto>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.QuanLyPhong)]
    public async Task<IActionResult> Create([FromBody] RoomTypeRequest request)
    {
        var result = await _roomTypeService.CreateAsync(request);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<RoomTypeDto>.Ok(result));
    }

    [HttpPut("{id}")]
    [HasPermission(Permissions.QuanLyPhong)]
    public async Task<IActionResult> Update(string id, [FromBody] RoomTypeRequest request)
    {
        var result = await _roomTypeService.UpdateAsync(id, request);
        return Ok(ApiResponse<RoomTypeDto>.Ok(result));
    }

    [HttpDelete("{id}")]
    [HasPermission(Permissions.QuanLyPhong)]
    public async Task<IActionResult> Delete(string id)
    {
        await _roomTypeService.DeleteAsync(id);
        return NoContent();
    }
}
