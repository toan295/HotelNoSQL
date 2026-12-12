using System.Globalization;
using HotelNoSQL.Api.Services;

namespace HotelNoSQL.Api.Tests.Services;

public class InvoicePdfBuilderTests
{
    private static void ChayVoiDinhDangTienVietNam(Action hanhDong)
    {
        var cuKy = CultureInfo.CurrentCulture;
        try
        {
            var soVietNam = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
            soVietNam.NumberGroupSeparator = ".";
            soVietNam.NumberDecimalSeparator = ",";

            var vanHoa = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            vanHoa.NumberFormat = soVietNam;

            CultureInfo.CurrentCulture = vanHoa;
            hanhDong();
        }
        finally
        {
            CultureInfo.CurrentCulture = cuKy;
        }
    }

    [Theory]
    [InlineData(1000000, "1.000.000 đ")]
    [InlineData(0, "0 đ")]
    [InlineData(500, "500 đ")]
    public void Vnd_DinhDangDungChuanTienVietNam(decimal input, string expected)
    {
        ChayVoiDinhDangTienVietNam(() =>
        {
            var ket = InvoicePdfBuilder.Vnd(input);
            Assert.Equal(expected, ket);
        });
    }

    [Fact]
    public void Vnd_CoPhanThapPhan_LamTronDenSoNguyenGan_AwayFromZero()
    {
        ChayVoiDinhDangTienVietNam(() =>
        {
            var ket = InvoicePdfBuilder.Vnd(1500.5m);
            Assert.Equal("1.501 đ", ket);
        });
    }

    [Theory]
    [InlineData("DA_THANH_TOAN", "Đã thanh toán")]
    [InlineData("THANH_TOAN_MOT_PHAN", "Thanh toán một phần")]
    [InlineData("CHUA_THANH_TOAN", "Chưa thanh toán")]
    [InlineData("MA_KHONG_XAC_DINH", "Chưa thanh toán")]
    public void TrangThai_AnhXaDungNhanTiengViet(string ma, string expected)
    {
        var ket = InvoicePdfBuilder.TrangThai(ma);
        Assert.Equal(expected, ket);
    }
}
