namespace HotelNoSQL.Api.Services.Payments;

public class PaymentOptions
{
    public const string SectionName = "Payment";

    public BankAccountOptions Bank { get; set; } = new();

    public bool DemoMode { get; set; }

    public int TransferExpiryMinutes { get; set; } = 15;

    public string WebhookSecret { get; set; } = string.Empty;

    public SePayOptions SePay { get; set; } = new();

    public bool BankDaCauHinh =>
        System.Text.RegularExpressions.Regex.IsMatch(Bank.BankBin ?? string.Empty, @"^\d{6}$")
        && System.Text.RegularExpressions.Regex.IsMatch(Bank.AccountNumber ?? string.Empty, @"^\d{6,19}$")
        && !string.IsNullOrWhiteSpace(Bank.AccountName);
}

public static class PaymentOptionsExtensions
{
    private static readonly BankAccountOptions TaiKhoanMau = new() { BankName = "Ngân hàng mẫu (THỬ NGHIỆM - đừng chuyển tiền thật)", BankBin = "970436", AccountNumber = "0000000000", AccountName = "HotelNoSQL HOTEL TEST" };

    public static BankAccountOptions BankHieuLuc(this PaymentOptions o) => o.BankDaCauHinh || !o.DemoMode ? o.Bank : TaiKhoanMau;
}

public class BankAccountOptions
{
    public string BankName { get; set; } = string.Empty;
    public string BankBin { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
}

public class SePayOptions
{
    public string ApiKey { get; set; } = string.Empty;
}
