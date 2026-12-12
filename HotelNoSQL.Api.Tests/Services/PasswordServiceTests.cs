using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;

namespace HotelNoSQL.Api.Tests.Services;

public class PasswordServiceTests
{
    [Theory]
    [InlineData("12345678")]
    [InlineData("MatKhau@2026")]
    [InlineData("a b c d e f g h")]
    public void KiemTraMatKhauMoi_HopLe_KhongNemLoi(string matKhau)
        => PasswordService.KiemTraMatKhauMoi(matKhau);

    [Theory]
    [InlineData(null, "MAT_KHAU_QUA_NGAN")]
    [InlineData("", "MAT_KHAU_QUA_NGAN")]
    [InlineData("1234567", "MAT_KHAU_QUA_NGAN")]
    public void KiemTraMatKhauMoi_QuaNgan_NemApiException(string? matKhau, string maLoi)
    {
        var ex = Assert.Throws<ApiException>(() => PasswordService.KiemTraMatKhauMoi(matKhau));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(maLoi, ex.Code);
    }

    [Fact]
    public void KiemTraMatKhauMoi_QuaDai_NemApiException()
    {
        PasswordService.KiemTraMatKhauMoi(new string('a', PasswordService.DoDaiToiDa));
        var ex = Assert.Throws<ApiException>(() => PasswordService.KiemTraMatKhauMoi(new string('a', PasswordService.DoDaiToiDa + 1)));
        Assert.Equal("MAT_KHAU_QUA_DAI", ex.Code);
    }

    [Fact]
    public void KiemTraMatKhauMoi_ToanKhoangTrang_NemApiException()
    {
        var ex = Assert.Throws<ApiException>(() => PasswordService.KiemTraMatKhauMoi("          "));
        Assert.Equal("MAT_KHAU_KHONG_HOP_LE", ex.Code);
    }

    [Fact]
    public void TaoToken_DuDaiVaKhongTrungNhau_VaAnToanTrongDuongDan()
    {
        var cacToken = Enumerable.Range(0, 500).Select(_ => PasswordService.TaoToken()).ToList();

        Assert.Equal(500, cacToken.Distinct().Count());
        Assert.All(cacToken, t =>
        {
            Assert.True(t.Length >= 43);
            Assert.Matches("^[A-Za-z0-9_-]+$", t);
        });
    }

    [Fact]
    public void BamToken_XacDinh_DaiDung64Hex_VaKhongLoToken()
    {
        var token = PasswordService.TaoToken();
        var hash = PasswordService.BamToken(token);

        Assert.Equal(hash, PasswordService.BamToken(token));
        Assert.Equal(64, hash.Length);
        Assert.Matches("^[0-9a-f]{64}$", hash);
        Assert.DoesNotContain(token, hash);
        Assert.NotEqual(hash, PasswordService.BamToken(token + "x"));
    }

    [Fact]
    public void BamToken_VectorChuan_SHA256_abc()
        => Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", PasswordService.BamToken("abc"));
}
