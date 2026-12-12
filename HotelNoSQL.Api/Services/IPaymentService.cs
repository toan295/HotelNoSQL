using HotelNoSQL.Api.DTOs.Payments;

namespace HotelNoSQL.Api.Services;

public interface IPaymentService
{
    Task<TransferDto> CreateTransferAsync(CreateTransferRequest request, CurrentUser user);
    Task<TransferDto> GetTransferAsync(string maGiaoDich, CurrentUser user);
    Task<TransferDto> CancelTransferAsync(string maGiaoDich, CurrentUser user);
    Task<TransferDto> SimulatePaidAsync(string maGiaoDich, CurrentUser user);
    Task<List<TransferDto>> ListPendingForReferenceAsync(string loaiThamChieu, string maThamChieu);

    Task<BankNotificationResultDto> HandleBankNotificationAsync(BankNotificationRequest request, string? signature);

    Task<BankNotificationResultDto?> HandleSePayWebhookAsync(SePayWebhookRequest request, string? authorization);
}
