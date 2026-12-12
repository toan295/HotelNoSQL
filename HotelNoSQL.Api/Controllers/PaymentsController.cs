using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Domain;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Payments;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/payments")]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpPost("transfers")]
    [HasPermission(Permissions.ThanhToan, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> CreateTransfer([FromBody] CreateTransferRequest request)
    {
        var result = await _paymentService.CreateTransferAsync(request, CurrentUser.From(User));
        return StatusCode(StatusCodes.Status201Created, ApiResponse<TransferDto>.Ok(result));
    }

    [HttpGet("transfers/{maGiaoDich}")]
    [HasPermission(Permissions.ThanhToan, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> GetTransfer(string maGiaoDich)
        => Ok(ApiResponse<TransferDto>.Ok(await _paymentService.GetTransferAsync(maGiaoDich, CurrentUser.From(User))));

    [HttpPost("transfers/{maGiaoDich}/simulate-paid")]
    [HasPermission(Permissions.ThanhToan, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> SimulatePaid(string maGiaoDich)
        => Ok(ApiResponse<TransferDto>.Ok(await _paymentService.SimulatePaidAsync(maGiaoDich, CurrentUser.From(User))));

    [HttpPost("transfers/{maGiaoDich}/cancel")]
    [HasPermission(Permissions.ThanhToan, AllowRoles = "KHACH_HANG")]
    public async Task<IActionResult> CancelTransfer(string maGiaoDich)
        => Ok(ApiResponse<TransferDto>.Ok(await _paymentService.CancelTransferAsync(maGiaoDich, CurrentUser.From(User))));

    [HttpGet("transfers/pending")]
    [HasPermission(Permissions.ThanhToan)]
    public async Task<IActionResult> PendingTransfers([FromQuery] string maThamChieu, [FromQuery] string loaiThamChieu = "HOA_DON")
        => Ok(ApiResponse<List<TransferDto>>.Ok(await _paymentService.ListPendingForReferenceAsync(loaiThamChieu, maThamChieu)));

    [HttpPost("webhooks/sepay")]
    [AllowAnonymous]
    public async Task<IActionResult> SePayWebhook([FromBody] SePayWebhookRequest request, [FromHeader(Name = "Authorization")] string? authorization)
    {
        await _paymentService.HandleSePayWebhookAsync(request, authorization);
        return Ok(new { success = true });
    }

    [HttpPost("webhooks/bank")]
    [AllowAnonymous]
    public async Task<IActionResult> BankWebhook([FromBody] BankNotificationRequest request, [FromHeader(Name = "X-Signature")] string? signature)
        => Ok(ApiResponse<BankNotificationResultDto>.Ok(await _paymentService.HandleBankNotificationAsync(request, signature)));

    private static object TaoMeta(int page, int pageSize, int total)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        return new { page, pageSize, totalItems = total, totalPages = (int)Math.Ceiling(total / (double)pageSize) };
    }
}
