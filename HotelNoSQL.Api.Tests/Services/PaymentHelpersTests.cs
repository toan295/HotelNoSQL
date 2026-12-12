using HotelNoSQL.Api.DTOs.Payments;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Api.Services.Payments;

namespace HotelNoSQL.Api.Tests.Services;

public class PaymentHelpersTests
{
    [Fact]
    public void Crc16Ccitt_VectorChuan_123456789_Bang_29B1()
    {
        Assert.Equal((ushort)0x29B1, VietQrBuilder.Crc16Ccitt("123456789"));
    }

    [Fact]
    public void BuildPayload_CoDayDuCacTruongVaCrcKhop()
    {
        var payload = VietQrBuilder.BuildPayload("970436", "0123456789", 450000m, "HotelNoSQL GD202609260001");

        Assert.StartsWith("000201010212", payload);
        Assert.Contains("0010A000000727", payload);
        Assert.Contains("0006970436", payload);
        Assert.Contains("01100123456789", payload);
        Assert.Contains("5303704", payload);
        Assert.Contains("540645000" + "0", payload);
        Assert.Contains("5802VN", payload);
        Assert.Contains("HotelNoSQL GD202609260001", payload);

        var phanTruoc = payload[..^4];
        Assert.EndsWith("6304", phanTruoc);
        Assert.Equal(VietQrBuilder.Crc16Ccitt(phanTruoc).ToString("X4"), payload[^4..]);
    }

    [Fact]
    public void RenderPng_TraVeAnhPngHopLe()
    {
        var png = VietQrBuilder.RenderPng("HotelNoSQL");
        Assert.True(png.Length > 100);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
    }

    private static BankNotificationRequest MauThongBao() => new()
    {
        MaGiaoDichNganHang = "FT2609261234",
        SoTaiKhoanNhan = "0123456789",
        SoTien = 450000m,
        NoiDung = "HotelNoSQL GD202609260001",
        ThoiGian = new DateTime(2026, 9, 26, 10, 30, 0)
    };

    [Fact]
    public void ChuKy_DungKhoa_XacThucThanhCong()
    {
        var n = MauThongBao();
        var chuKy = WebhookSignature.Sign("bi-mat", n);
        Assert.True(WebhookSignature.Verify("bi-mat", n, chuKy));
        Assert.True(WebhookSignature.Verify("bi-mat", n, chuKy.ToUpperInvariant()));
    }

    [Fact]
    public void ChuKy_SaiKhoa_HoacThieu_BiTuChoi()
    {
        var n = MauThongBao();
        var chuKy = WebhookSignature.Sign("bi-mat", n);
        Assert.False(WebhookSignature.Verify("khoa-khac", n, chuKy));
        Assert.False(WebhookSignature.Verify("bi-mat", n, null));
        Assert.False(WebhookSignature.Verify("bi-mat", n, ""));
        Assert.False(WebhookSignature.Verify("", n, chuKy));
    }

    [Fact]
    public void ChuKy_SuaBatKyTruongNaoSauKhiKy_BiTuChoi()
    {
        var n = MauThongBao();
        var chuKy = WebhookSignature.Sign("bi-mat", n);

        n.SoTien = 1m;
        Assert.False(WebhookSignature.Verify("bi-mat", n, chuKy));

        n = MauThongBao(); n.NoiDung = "HotelNoSQL GD202609260002";
        Assert.False(WebhookSignature.Verify("bi-mat", n, chuKy));

        n = MauThongBao(); n.SoTaiKhoanNhan = "999";
        Assert.False(WebhookSignature.Verify("bi-mat", n, chuKy));

        n = MauThongBao(); n.MaGiaoDichNganHang = "FT-KHAC";
        Assert.False(WebhookSignature.Verify("bi-mat", n, chuKy));
    }

    [Theory]
    [InlineData("HotelNoSQL GD202609260001", "GD20260926-0001")]
    [InlineData("hotelnosql gd202609260001", "GD20260926-0001")]
    [InlineData("HotelNoSQL  GD 2026 0926 0001", "GD20260926-0001")]
    [InlineData("NGUYEN VAN A chuyen tien HotelNoSQL GD20260926-0001 cam on", "GD20260926-0001")]
    [InlineData("HotelNoSQLGD202609260012", "GD20260926-0012")]
    public void TrichMaGiaoDich_TimDuocMa(string noiDung, string mongDoi)
        => Assert.Equal(mongDoi, PaymentService.TrichMaGiaoDich(noiDung));

    [Theory]
    [InlineData("chuyen tien tro")]
    [InlineData("HotelNoSQL")]
    [InlineData("GD2026092600")]
    [InlineData("")]
    public void TrichMaGiaoDich_KhongCoMa_TraNull(string noiDung)
        => Assert.Null(PaymentService.TrichMaGiaoDich(noiDung));
}
