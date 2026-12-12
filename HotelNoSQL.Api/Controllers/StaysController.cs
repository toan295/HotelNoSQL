using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Domain;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/stays/{maPhieuNhan}/{maPhong}")]
[Authorize]
public class StaysController : ControllerBase
{
    private readonly IStayService _stayService;

    public StaysController(IStayService stayService)
    {
        _stayService = stayService;
    }

    [HttpPost("services")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> AddService(string maPhieuNhan, string maPhong, [FromBody] AddStayServiceRequest request)
    {
        var result = await _stayService.AddServiceAsync(maPhieuNhan, maPhong, request);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<StayServiceUsageDto>.Ok(result));
    }

    [HttpDelete("services/{maChiTietDV:int}")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> VoidService(string maPhieuNhan, string maPhong, int maChiTietDV, [FromQuery] string? lyDo)
    {
        var result = await _stayService.VoidServiceAsync(maPhieuNhan, maPhong, maChiTietDV, lyDo);
        return Ok(ApiResponse<StayServiceUsageDto>.Ok(result));
    }

    [HttpGet("services")]
    [HasPermission(Permissions.XemLuuTru)]
    public async Task<IActionResult> GetServices(string maPhieuNhan, string maPhong)
    {
        var result = await _stayService.GetServicesAsync(maPhieuNhan, maPhong);
        return Ok(ApiResponse<List<StayServiceUsageDto>>.Ok(result));
    }

    [HttpGet("change-room-preview")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> ChangeRoomPreview(string maPhieuNhan, string maPhong, [FromQuery] string? maPhongMoi)
        => Ok(ApiResponse<ChangeRoomPreviewDto>.Ok(await _stayService.XemTruocDoiPhongAsync(maPhieuNhan, maPhong, maPhongMoi)));

    [HttpGet("extend-preview")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> ExtendPreview(string maPhieuNhan, string maPhong, [FromQuery] DateOnly ngayTraMoi)
        => Ok(ApiResponse<ExtendPreviewDto>.Ok(await _stayService.XemTruocGiaHanAsync(maPhieuNhan, maPhong, ngayTraMoi)));

    [HttpPost("change-room")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> ChangeRoom(string maPhieuNhan, string maPhong, [FromBody] ChangeRoomRequest request)
    {
        var result = await _stayService.ChangeRoomAsync(maPhieuNhan, maPhong, request);
        return Ok(ApiResponse<ChangeRoomResultDto>.Ok(result));
    }

    [HttpPost("extend")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> Extend(string maPhieuNhan, string maPhong, [FromBody] ExtendStayRequest request)
    {
        var result = await _stayService.ExtendAsync(maPhieuNhan, maPhong, request);
        return Ok(ApiResponse<ExtendStayResultDto>.Ok(result));
    }

    [HttpGet("check-out-info")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> CheckOutInfo(string maPhieuNhan, string maPhong, [FromQuery] bool apDungPhuThuTreGio = false)
        => Ok(ApiResponse<CheckOutInfoDto>.Ok(await _stayService.XemTruocTraPhongAsync(maPhieuNhan, maPhong, apDungPhuThuTreGio)));

    [HttpPost("check-out")]
    [HasPermission(Permissions.ThaoTacLeTan)]
    public async Task<IActionResult> CheckOut(string maPhieuNhan, string maPhong, [FromBody] CheckOutRequest? request)
    {
        var result = await _stayService.CheckOutAsync(maPhieuNhan, maPhong, request ?? new CheckOutRequest(), CurrentUser.From(User));
        return Ok(ApiResponse<CheckOutResultDto>.Ok(result));
    }

    [HttpGet("folio")]
    [HasPermission(Permissions.XemLuuTru, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> GetFolio(string maPhieuNhan, string maPhong)
    {
        var result = await _stayService.GetFolioAsync(maPhieuNhan, maPhong, CurrentUser.From(User));
        return Ok(ApiResponse<FolioDto>.Ok(result));
    }
}

[ApiController]
[Route("api/v1/stays")]
[HasPermission(Permissions.XemLuuTru)]
public class StaysQueryController : ControllerBase
{
    private readonly IStayService _stayService;

    public StaysQueryController(IStayService stayService)
    {
        _stayService = stayService;
    }

    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? maPhong, [FromQuery] string? trangThai)
    {
        var result = await _stayService.SearchAsync(maPhong, trangThai);
        return Ok(ApiResponse<List<StaySummaryDto>>.Ok(result));
    }
}
