using System.Globalization;

namespace HotelNoSQL.Web.Helpers;

public static class MoneyFormatter
{
    private static readonly CultureInfo Vn = CultureInfo.GetCultureInfo("vi-VN");

    public static string ToVnd(this decimal amount)
        => amount.ToString("N0", Vn) + "đ";
}
