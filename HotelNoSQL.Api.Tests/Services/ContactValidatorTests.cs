using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;

namespace HotelNoSQL.Api.Tests.Services;

public class ContactValidatorTests
{
    [Theory]
    [InlineData("012345678")]
    [InlineData("0912345678")]
    [InlineData("123456789012345")]
    public void KiemTraSoDT_DoDaiHopLe_KhongNemLoi(string sdt)
    {
        var ket = ContactValidator.KiemTraSoDT(sdt);
        Assert.Equal(sdt, ket);
    }

    [Theory]
    [InlineData("12345678")]
    [InlineData("1234567890123456")]
    [InlineData("091-234-5678")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void KiemTraSoDT_KhongHopLe_NemApiException(string? sdt)
    {
        var ex = Assert.Throws<ApiException>(() => ContactValidator.KiemTraSoDT(sdt));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public void KiemTraSoDT_CoKhoangTrangThua_TuDongTrim()
    {
        var ket = ContactValidator.KiemTraSoDT("  0912345678  ");
        Assert.Equal("0912345678", ket);
    }

    [Theory]
    [InlineData("a@b.com")]
    [InlineData("nguoi.dung+test@domain.co")]
    public void KiemTraEmail_HopLe_KhongNemLoi(string email)
    {
        var ex = Record.Exception(() => ContactValidator.KiemTraEmail(email));
        Assert.Null(ex);
    }

    [Theory]
    [InlineData("khong-phai-email")]
    [InlineData("thieu-domain@")]
    [InlineData("@thieu-local.com")]
    [InlineData("co khoang trang@domain.com")]
    public void KiemTraEmail_SaiDinhDang_NemApiException(string email)
    {
        var ex = Assert.Throws<ApiException>(() => ContactValidator.KiemTraEmail(email));
        Assert.Equal(400, ex.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void KiemTraEmail_RongHoacNull_KhongBatBuoc_KhongNemLoi(string? email)
    {
        var ex = Record.Exception(() => ContactValidator.KiemTraEmail(email));
        Assert.Null(ex);
    }
}
