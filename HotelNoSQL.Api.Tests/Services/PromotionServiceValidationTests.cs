using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain.Enums;

namespace HotelNoSQL.Api.Tests.Services;

public class PromotionServiceValidationTests
{
    [Fact]
    public void KiemTraNgay_KetThucSauBatDau_KhongNemLoi()
    {
        var ex = Record.Exception(() => PromotionService.KiemTraNgay(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)));
        Assert.Null(ex);
    }

    [Fact]
    public void KiemTraNgay_KetThucBangBatDau_KhongNemLoi()
    {
        var ngay = new DateOnly(2026, 1, 1);
        var ex = Record.Exception(() => PromotionService.KiemTraNgay(ngay, ngay));
        Assert.Null(ex);
    }

    [Fact]
    public void KiemTraNgay_KetThucTruocBatDau_NemApiException400()
    {
        var ex = Assert.Throws<ApiException>(() => PromotionService.KiemTraNgay(new DateOnly(2026, 1, 31), new DateOnly(2026, 1, 1)));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("KHOANG_NGAY_KHONG_HOP_LE", ex.Code);
    }

    [Theory]
    [InlineData(LoaiKhuyenMai.PHAN_TRAM)]
    [InlineData(LoaiKhuyenMai.SO_TIEN_CO_DINH)]
    public void KiemTraGiaTri_KhacQuaTang_ThieuGiaTri_NemApiException400(LoaiKhuyenMai loai)
    {
        var ex = Assert.Throws<ApiException>(() => PromotionService.KiemTraGiaTri(loai, null));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("THIEU_GIA_TRI_KHUYEN_MAI", ex.Code);
        Assert.Equal("giaTri", ex.Field);
    }

    [Theory]
    [InlineData(LoaiKhuyenMai.PHAN_TRAM)]
    [InlineData(LoaiKhuyenMai.SO_TIEN_CO_DINH)]
    public void KiemTraGiaTri_KhacQuaTang_CoGiaTri_KhongNemLoi(LoaiKhuyenMai loai)
    {
        var ex = Record.Exception(() => PromotionService.KiemTraGiaTri(loai, 10));
        Assert.Null(ex);
    }

    [Fact]
    public void KiemTraGiaTri_QuaTang_KhongCanGiaTri_KhongNemLoi()
    {
        var ex = Record.Exception(() => PromotionService.KiemTraGiaTri(LoaiKhuyenMai.QUA_TANG, null));
        Assert.Null(ex);
    }

    [Theory]
    [InlineData("PHAN_TRAM", LoaiKhuyenMai.PHAN_TRAM)]
    [InlineData("phan_tram", LoaiKhuyenMai.PHAN_TRAM)]
    [InlineData("SO_TIEN_CO_DINH", LoaiKhuyenMai.SO_TIEN_CO_DINH)]
    [InlineData("QUA_TANG", LoaiKhuyenMai.QUA_TANG)]
    public void ParseLoaiKM_ChuoiHopLe_TraDungEnum(string input, LoaiKhuyenMai expected)
    {
        var ket = PromotionService.ParseLoaiKM(input);
        Assert.Equal(expected, ket);
    }

    [Theory]
    [InlineData("KHONG_TON_TAI")]
    [InlineData("")]
    [InlineData("PHAN TRAM")]
    public void ParseLoaiKM_ChuoiKhongHopLe_NemApiException400(string input)
    {
        var ex = Assert.Throws<ApiException>(() => PromotionService.ParseLoaiKM(input));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("LOAI_KHUYEN_MAI_KHONG_HOP_LE", ex.Code);
    }
}
