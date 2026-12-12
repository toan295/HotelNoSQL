using System.Text.RegularExpressions;
using HotelNoSQL.Api.Middlewares;

namespace HotelNoSQL.Api.Services;

public static class ContactValidator
{
    private static readonly Regex SoDTPattern = new(@"^[0-9]{9,15}$", RegexOptions.Compiled);
    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

    public static string KiemTraSoDT(string? soDT, string field = "soDT")
    {
        if (string.IsNullOrWhiteSpace(soDT))
            throw new ApiException(StatusCodes.Status400BadRequest, "THIEU_SO_DIEN_THOAI", "Số điện thoại là bắt buộc.", field);

        var sdt = soDT.Trim();
        if (!SoDTPattern.IsMatch(sdt))
            throw new ApiException(StatusCodes.Status400BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE", "Số điện thoại chỉ gồm 9-15 chữ số.", field);

        if (sdt.Distinct().Count() == 1)
            throw new ApiException(StatusCodes.Status400BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE", "Số điện thoại không hợp lệ (toàn một chữ số lặp lại).", field);

        return sdt;
    }

    public static string? ChuanHoaEmail(string? email) => string.IsNullOrWhiteSpace(email) ? null : email.Trim();

    public static void KiemTraEmail(string? email, string field = "email")
    {
        if (string.IsNullOrWhiteSpace(email)) return;

        var mail = email.Trim();
        if (mail.Length > 100 || !EmailPattern.IsMatch(mail))
            throw new ApiException(StatusCodes.Status400BadRequest, "EMAIL_KHONG_HOP_LE", "Địa chỉ email không hợp lệ.", field);
    }
}
