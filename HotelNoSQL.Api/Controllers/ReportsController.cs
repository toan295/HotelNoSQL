using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Domain;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Reports;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/reports")]
[HasPermission(Permissions.XemBaoCao)]
[ServiceFilter(typeof(HotelNoSQL.Api.Middlewares.KhoangNgayBaoCaoFilter))]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;
    private readonly IManagementReportService _management;
    private readonly HotelNoSQL.Api.Services.Finance.IManagementReportExporter _exporter;

    public ReportsController(IReportService reportService, IManagementReportService management, HotelNoSQL.Api.Services.Finance.IManagementReportExporter exporter)
    {
        _exporter = exporter;
        _reportService = reportService;
        _management = management;
    }

    [HttpGet("revenue")]
    public async Task<IActionResult> Revenue([FromQuery] DateOnly from, [FromQuery] DateOnly to)
        => Ok(ApiResponse<RevenueReportDto>.Ok(await _reportService.RevenueAsync(from, to)));

    [HttpGet("occupancy")]
    public async Task<IActionResult> Occupancy([FromQuery] DateOnly from, [FromQuery] DateOnly to)
        => Ok(ApiResponse<OccupancyReportDto>.Ok(await _reportService.OccupancyAsync(from, to)));

    [HttpGet("guests")]
    public async Task<IActionResult> Guests([FromQuery] DateOnly from, [FromQuery] DateOnly to)
        => Ok(ApiResponse<GuestReportDto>.Ok(await _reportService.GuestsAsync(from, to)));

    [HttpGet("overview")]
    public async Task<IActionResult> Overview([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] string? nhomTheo)
        => Ok(ApiResponse<OverviewReportDto>.Ok(await _management.GetOverviewAsync(from, to, nhomTheo)));

    [HttpGet("revenue-breakdown")]
    public async Task<IActionResult> RevenueBreakdown([FromQuery] DateOnly from, [FromQuery] DateOnly to)
        => Ok(ApiResponse<RevenueBreakdownDto>.Ok(await _management.GetRevenueBreakdownAsync(from, to)));

    [HttpGet("bookings")]
    public async Task<IActionResult> Bookings([FromQuery] DateOnly from, [FromQuery] DateOnly to)
        => Ok(ApiResponse<BookingReportDto>.Ok(await _management.GetBookingReportAsync(from, to)));

    [HttpGet("debts")]
    public async Task<IActionResult> Debts()
        => Ok(ApiResponse<DebtReportDto>.Ok(await _management.GetDebtsAsync()));

    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] string? dinhDang)
    {
        var (noi, tenFile, loai) = await _exporter.XuatAsync(from, to, dinhDang, CurrentUser.From(User));
        return File(noi, loai, tenFile);
    }
}
