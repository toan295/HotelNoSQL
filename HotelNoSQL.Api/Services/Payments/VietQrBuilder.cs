using System.Globalization;
using System.Text;
using QRCoder;

namespace HotelNoSQL.Api.Services.Payments;

public static class VietQrBuilder
{
    public static string BuildPayload(string bankBin, string accountNumber, decimal amount, string content)
    {
        var nguoiThuHuong = Field("00", bankBin) + Field("01", accountNumber);
        var thongTinTaiKhoan = Field("00", "A000000727") + Field("01", nguoiThuHuong) + Field("02", "QRIBFTTA");

        var sb = new StringBuilder();
        sb.Append(Field("00", "01"));
        sb.Append(Field("01", "12"));
        sb.Append(Field("38", thongTinTaiKhoan));
        sb.Append(Field("53", "704"));
        sb.Append(Field("54", Math.Round(amount, 0).ToString(CultureInfo.InvariantCulture)));
        sb.Append(Field("58", "VN"));
        sb.Append(Field("62", Field("08", content)));
        sb.Append("6304");

        return sb + Crc16Ccitt(sb.ToString()).ToString("X4", CultureInfo.InvariantCulture);
    }

    public static ushort Crc16Ccitt(string data)
    {
        ushort crc = 0xFFFF;
        foreach (var b in Encoding.ASCII.GetBytes(data))
        {
            crc ^= (ushort)(b << 8);
            for (var i = 0; i < 8; i++)
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
        }
        return crc;
    }

    public static byte[] RenderPng(string payload, int pixelsPerModule = 8)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(pixelsPerModule);
    }

    private static string Field(string id, string value)
        => id + value.Length.ToString("00", CultureInfo.InvariantCulture) + value;
}
