using System.Text.Json;
using HotelNoSQL.Web.Helpers;

namespace HotelNoSQL.Web.Tests;

public class DanhGiaHelperTests
{
    [Theory]
    [InlineData("Nguyễn Văn An", "Nguyễn V***")]
    [InlineData("  Trần   Thị Bé ", "Trần T***")]
    [InlineData("Linh", "L***")]
    [InlineData("", "Khách")]
    [InlineData(null, "Khách")]
    public void RutGonTen(string? vao, string ra) => Assert.Equal(ra, DanhGiaHelper.RutGonTen(vao));

    [Fact]
    public void ConTrong7Ngay_BienDung()
    {
        var t = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.True(DanhGiaHelper.ConTrong7Ngay(t, t.AddDays(7)));
        Assert.False(DanhGiaHelper.ConTrong7Ngay(t, t.AddDays(7).AddMinutes(1)));
        Assert.True(DanhGiaHelper.ConTrong7Ngay(t, t));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    [InlineData(11, 3)]
    public void SoTrang(long tong, int ra) => Assert.Equal(ra, DanhGiaHelper.SoTrang(tong));

    [Theory]
    [InlineData(null, "newest")]
    [InlineData("HIGHEST", "highest")]
    [InlineData("lowest", "lowest")]
    [InlineData("oldest", "oldest")]
    [InlineData("'; drop table", "newest")]
    public void ChuanHoaSapXep(string? vao, string ra) => Assert.Equal(ra, DanhGiaHelper.ChuanHoaSapXep(vao));

    [Theory]
    [InlineData(0, null)]
    [InlineData(6, null)]
    [InlineData(3, 3)]
    [InlineData(null, null)]
    public void ChuanHoaSao(int? vao, int? ra) => Assert.Equal(ra, DanhGiaHelper.ChuanHoaSao(vao));

    [Fact]
    public void RouteLoc_GiuTrangThaiLoc_BoMacDinh()
    {
        Assert.Empty(DanhGiaHelper.RouteLoc(1, null, "newest"));
        var d = DanhGiaHelper.RouteLoc(3, 4, "highest");
        Assert.Equal(("3", "4", "highest"), (d["trang"], d["sao"], d["sapXep"]));
    }

    [Fact]
    public void PhanTram_VaDiemTb()
    {
        Assert.Equal(0, DanhGiaHelper.PhanTram(3, 0));
        Assert.Equal(40, DanhGiaHelper.PhanTram(4, 10));
        Assert.Equal("4,1", DanhGiaHelper.DiemTb(4.09));
    }

    [Theory]
    [InlineData("view", "Hướng nhìn")]
    [InlineData("areaM2", "Diện tích (m²)")]
    [InlineData("floorRangeX", "Floor range x")]
    [InlineData("bedType", "Loại giường")]
    public void TenKhoa(string vao, string ra) => Assert.Equal(ra, DanhGiaHelper.TenKhoa(vao));

    [Fact]
    public void GiaTriDon_BoolSoVaTien()
    {
        using var doc = JsonDocument.Parse("""{"a":true,"b":false,"c":22,"d":200000,"e":"vườn","f":null}""");
        var r = doc.RootElement;
        Assert.Equal("Có", DanhGiaHelper.GiaTriDon("a", r.GetProperty("a")));
        Assert.Equal("Không", DanhGiaHelper.GiaTriDon("b", r.GetProperty("b")));
        Assert.Equal("22", DanhGiaHelper.GiaTriDon("areaM2", r.GetProperty("c")));
        Assert.Contains("200.000", DanhGiaHelper.GiaTriDon("extraGuestFee", r.GetProperty("d")));
        Assert.Equal("vườn", DanhGiaHelper.GiaTriDon("view", r.GetProperty("e")));
        Assert.Equal("—", DanhGiaHelper.GiaTriDon("x", r.GetProperty("f")));
    }

    [Theory]
    [InlineData("chinh-sach", "Chính sách")]
    [InlineData(null, "Khác")]
    [InlineData("tien-ich", "Tien ich")]
    public void TenNhomFaq(string? vao, string ra) => Assert.Equal(ra, DanhGiaHelper.TenNhomFaq(vao));

    [Theory]
    [InlineData("LP01", true)]
    [InlineData("BK20261105-0001", true)]
    [InlineData("../etc", false)]
    [InlineData("a b", false)]
    [InlineData("", false)]
    public void MaThamChieu_KiemTraMaTrenUrl(string ma, bool hopLe) => Assert.Equal(hopLe, MaThamChieu.HopLe(ma));
}
