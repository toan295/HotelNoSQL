using System.Globalization;
using System.Text;

namespace HotelNoSQL.Desktop.ViewModels;

public static class HopThoai
{
    public static Func<string, string, bool> XacNhan { get; set; } = (tieuDe, noiDung) =>
        System.Windows.MessageBox.Show(noiDung, tieuDe, System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning) == System.Windows.MessageBoxResult.Yes;
}

public static class VanBan
{
    public static string BoDau(string s)
    {
        var d = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var c in d)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c == 'đ' ? 'd' : c == 'Đ' ? 'D' : c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
