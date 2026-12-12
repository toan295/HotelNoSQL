using System.Globalization;
using System.Windows.Data;

namespace HotelNoSQL.Desktop.Converters;

public sealed class MaxValueConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var giaTri = value is double d ? d : 0d;
        var toiThieu = parameter is null ? 0d : double.Parse(parameter.ToString()!, CultureInfo.InvariantCulture);
        return Math.Max(giaTri, toiThieu);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
