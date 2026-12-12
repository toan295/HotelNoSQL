using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Domain;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/check-ins")]
[HasPermission(Permissions.ThaoTacLeTan)]
public class CheckInsController : ControllerBase
{
    private readonly ICheckInService _checkInService;

    public CheckInsController(ICheckInService checkInService)
    {
        _checkInService = checkInService;
    }

    [HttpPost]
    public async Task<IActionResult> WalkIn([FromBody] WalkInCheckInRequest request)
    {
        var result = await _checkInService.WalkInAsync(request);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<CheckInResultDto>.Ok(result));
    }
}
