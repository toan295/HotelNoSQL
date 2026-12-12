using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using HotelNoSQL.Api.DTOs.Payments;

namespace HotelNoSQL.Api.Services.Payments;

public static class WebhookSignature
{
    public static string Canonicalize(BankNotificationRequest n)
        => string.Join('|',
            n.MaGiaoDichNganHang,
            n.SoTaiKhoanNhan,
            Math.Round(n.SoTien, 0).ToString(CultureInfo.InvariantCulture),
            n.NoiDung,
            n.ThoiGian.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));

    public static string Sign(string secret, BankNotificationRequest n)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(Canonicalize(n)));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static bool Verify(string secret, BankNotificationRequest n, string? signature)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signature))
            return false;

        var expected = Encoding.ASCII.GetBytes(Sign(secret, n));
        var actual = Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
