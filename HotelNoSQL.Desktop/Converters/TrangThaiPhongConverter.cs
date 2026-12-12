using System.Globalization;
using System.Windows.Data;

namespace HotelNoSQL.Desktop.Converters;

public sealed class TrangThaiPhongConverter : IValueConverter
{
    public static string MoTa(string? maTrangThai) => maTrangThai switch
    {
        "VC" => "Trống, đã dọn",
        "VD" => "Trống, chưa dọn",
        "OC" => "Đang có khách",
        "OD" => "Có khách, cần dọn",
        "OOO" => "Ngừng phục vụ",
        _ => maTrangThai ?? ""
    };

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => MoTa(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
