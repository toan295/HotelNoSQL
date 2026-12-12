using System.Globalization;
using System.Windows.Data;
using HotelNoSQL.Desktop.Controls;

namespace HotelNoSQL.Desktop.Converters;

public class VndInputConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object parameter, CultureInfo culture)
        => value is decimal d && d > 0 ? MoneyInput.Dinh(d) : "";

    public object ConvertBack(object? value, Type targetType, object parameter, CultureInfo culture)
    {
        var chuSo = new string((value as string ?? "").Where(char.IsDigit).ToArray());
        if (chuSo.Length == 0) return 0m;
        if (chuSo.Length > 12) chuSo = chuSo[..12];
        return decimal.Parse(chuSo, CultureInfo.InvariantCulture);
    }
}
