using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Domain;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/invoices")]
[Authorize]
public class InvoicesController : ControllerBase
{
    private readonly IInvoiceService _invoiceService;

    public InvoicesController(IInvoiceService invoiceService)
    {
        _invoiceService = invoiceService;
    }

    [HttpGet]
    [HasPermission(Permissions.ThanhToan, Permissions.XemBaoCao)]
    public async Task<IActionResult> Search([FromQuery] InvoiceListQuery query)
    {
        var (items, total) = await _invoiceService.SearchAsync(query);
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var meta = new { page, pageSize, totalItems = total, totalPages = (int)Math.Ceiling(total / (double)pageSize) };
        return Ok(ApiResponse<List<InvoiceSummaryDto>>.Ok(items, meta));
    }

    [HttpGet("stats")]
    [HasPermission(Permissions.ThanhToan, Permissions.XemBaoCao)]
    public async Task<IActionResult> Stats([FromQuery] InvoiceListQuery query)
        => Ok(ApiResponse<InvoiceStatsDto>.Ok(await _invoiceService.GetStatsAsync(query)));

    [HttpGet("{maHD}/overview")]
    [HasPermission(Permissions.ThanhToan, Permissions.XemBaoCao)]
    public async Task<IActionResult> Overview(string maHD)
        => Ok(ApiResponse<InvoiceOverviewDto>.Ok(await _invoiceService.GetOverviewAsync(maHD, CurrentUser.From(User))));

    [HttpGet("{maHD}")]
    [HasPermission(Permissions.ThanhToan, Permissions.XemBaoCao, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> GetById(string maHD)
    {
        var result = await _invoiceService.GetAsync(maHD, CurrentUser.From(User));
        return Ok(ApiResponse<InvoiceDto>.Ok(result));
    }

    [HttpPost("{maHD}/payments")]
    [HasPermission(Permissions.ThanhToan)]
    public async Task<IActionResult> AddPayment(string maHD, [FromBody] PaymentRequest request)
    {
        var result = await _invoiceService.AddPaymentAsync(maHD, request, CurrentUser.From(User));
        return StatusCode(StatusCodes.Status201Created, ApiResponse<InvoiceDto>.Ok(result));
    }

    [HttpGet("{maHD}/export")]
    [HasPermission(Permissions.ThanhToan, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> Export(string maHD)
    {
        var (content, fileName) = await _invoiceService.ExportPdfAsync(maHD, CurrentUser.From(User));
        return File(content, "application/pdf", fileName);
    }
}
