using System.Text.RegularExpressions;

namespace HotelNoSQL.Web.Helpers;

public static partial class MaThamChieu
{
    [GeneratedRegex("^[A-Za-z0-9_-]{1,40}$")]
    private static partial Regex MauHopLe();

    public static bool HopLe(string? ma) => ma is not null && MauHopLe().IsMatch(ma);

    public static string? DoanDuongDan(string? ma) => HopLe(ma) ? Uri.EscapeDataString(ma!) : null;
}
