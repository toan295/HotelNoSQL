using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;

namespace HotelNoSQL.Api.Tests.Services;

public class RoleServiceValidationTests
{
    [Fact]
    public void ChuanHoaTen_TenHopLe_TraVeDaTrim()
    {
        var ket = RoleService.ChuanHoaTen("  LE_TAN_PHU  ");
        Assert.Equal("LE_TAN_PHU", ket);
    }

    [Fact]
    public void ChuanHoaTen_DungBien50KyTu_KhongNemLoi()
    {
        var ten50 = new string('A', 50);
        var ket = RoleService.ChuanHoaTen(ten50);
        Assert.Equal(ten50, ket);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ChuanHoaTen_RongHoacNull_NemApiException400(string? ten)
    {
        var ex = Assert.Throws<ApiException>(() => RoleService.ChuanHoaTen(ten));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("THIEU_TEN_VAI_TRO", ex.Code);
    }

    [Fact]
    public void ChuanHoaTen_VuotQua50KyTu_NemApiException400()
    {
        var ten51 = new string('A', 51);
        var ex = Assert.Throws<ApiException>(() => RoleService.ChuanHoaTen(ten51));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("TEN_VAI_TRO_QUA_DAI", ex.Code);
    }
}
