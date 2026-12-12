using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;

namespace HotelNoSQL.Api.Tests.Services;

public class RoomAvailabilityTests
{
    private static Phong TaoPhong(TinhTrangPhong tinhTrang) => new()
    {
        MaPhong = "P101",
        TenPhong = "101",
        TinhTrang = tinhTrang
    };

    [Theory]
    [InlineData(TinhTrangPhong.VC)]
    [InlineData(TinhTrangPhong.VI)]
    public void EnsureReady_PhongSachHoacDaKiemTra_KhongNemLoi(TinhTrangPhong tinhTrang)
    {
        var phong = TaoPhong(tinhTrang);
        var ex = Record.Exception(() => RoomAvailability.EnsureReady(phong));
        Assert.Null(ex);
    }

    [Theory]
    [InlineData(TinhTrangPhong.VD)]
    [InlineData(TinhTrangPhong.OC)]
    [InlineData(TinhTrangPhong.OD)]
    [InlineData(TinhTrangPhong.OOO)]
    public void EnsureReady_PhongChuaSanSang_NemApiException409(TinhTrangPhong tinhTrang)
    {
        var phong = TaoPhong(tinhTrang);
        var ex = Assert.Throws<ApiException>(() => RoomAvailability.EnsureReady(phong));
        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("PHONG_CHUA_SAN_SANG", ex.Code);
        Assert.Contains(phong.MaPhong, ex.Message);
    }
}
