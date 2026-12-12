using HotelNoSQL.Api.Services.Finance;

namespace HotelNoSQL.Api.Tests.Component;

public class CongNoQuaHanTests
{
    private static readonly DateOnly HomNay = new(2026, 11, 1);

    [Fact]
    public void ConNoVaDaTraPhongDuNgay_LaQuaHan()
        => Assert.Equal((true, 3), CongNoQuaHan.Tinh(1_000_000m, 200_000m, false, HomNay.AddDays(-3), HomNay, 1));

    [Fact]
    public void ChuaDenHan_VuaTraPhongHomNay_KhongQuaHan()
        => Assert.Equal((false, 0), CongNoQuaHan.Tinh(1_000_000m, 0m, false, HomNay, HomNay, 1));

    [Fact]
    public void KhachConDangO_KhongBaoGioQuaHan()
        => Assert.Equal((false, 0), CongNoQuaHan.Tinh(1_000_000m, 0m, true, HomNay.AddDays(-30), HomNay, 1));

    [Fact]
    public void DaThuDu_HoacThuThua_KhongQuaHan()
    {
        Assert.False(CongNoQuaHan.Tinh(500_000m, 500_000m, false, HomNay.AddDays(-9), HomNay, 1).QuaHan);
        Assert.False(CongNoQuaHan.Tinh(500_000m, 600_000m, false, HomNay.AddDays(-9), HomNay, 1).QuaHan);
    }

    [Fact]
    public void KhongCoNgayTraPhong_KhongQuaHan()
        => Assert.False(CongNoQuaHan.Tinh(500_000m, 0m, false, null, HomNay, 1).QuaHan);

    [Theory]
    [InlineData(3, 2, false)]
    [InlineData(3, 3, true)]
    [InlineData(3, 4, true)]
    [InlineData(0, 0, true)]
    [InlineData(-5, 0, true)]
    public void NguongTheoCauHinh(int soNgayHan, int daTraPhongCachDay, bool quaHan)
        => Assert.Equal(quaHan, CongNoQuaHan.Tinh(500_000m, 0m, false, HomNay.AddDays(-daTraPhongCachDay), HomNay, soNgayHan).QuaHan);
}
