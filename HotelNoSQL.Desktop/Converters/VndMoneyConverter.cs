using System.Globalization;
using System.Windows.Data;

namespace HotelNoSQL.Desktop.Converters;

public class VndMoneyConverter : IValueConverter
{
    private static readonly CultureInfo Vn = CultureInfo.GetCultureInfo("vi-VN");

    public object Convert(object? value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is null) return string.Empty;
        var amount = System.Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        return amount.ToString("N0", Vn) + "đ";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
