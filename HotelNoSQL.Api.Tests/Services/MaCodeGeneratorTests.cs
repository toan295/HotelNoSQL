using HotelNoSQL.Api.Services;

namespace HotelNoSQL.Api.Tests.Services;

public class MaCodeGeneratorTests
{
    [Fact]
    public void GenerateNext_KhongCoMaNaoTonTai_TraVeMaDauTien()
    {
        var ket = MaCodeGenerator.GenerateNext(Array.Empty<string>(), "LP", 2);
        Assert.Equal("LP01", ket);
    }

    [Fact]
    public void GenerateNext_CoMaTonTai_TraVeMaTiepTheo()
    {
        var existing = new[] { "LP01", "LP02", "LP05" };
        var ket = MaCodeGenerator.GenerateNext(existing, "LP", 2);
        Assert.Equal("LP06", ket);
    }

    [Fact]
    public void GenerateNext_MaKhongCungPrefix_BiBoQua()
    {
        var existing = new[] { "LP01", "DV99", "KM50" };
        var ket = MaCodeGenerator.GenerateNext(existing, "LP", 2);
        Assert.Equal("LP02", ket);
    }

    [Fact]
    public void GenerateNext_PrefixKhongPhanBietHoaThuong()
    {
        var existing = new[] { "lp03" };
        var ket = MaCodeGenerator.GenerateNext(existing, "LP", 2);
        Assert.Equal("LP04", ket);
    }

    [Theory]
    [InlineData(2, "CSVC01", "CSVC02")]
    [InlineData(3, "CSVC009", "CSVC010")]
    public void GenerateNext_PadWidth_DemDungSoChuSo(int padWidth, string maHienCo, string maMongDoi)
    {
        var ket = MaCodeGenerator.GenerateNext(new[] { maHienCo }, "CSVC", padWidth);
        Assert.Equal(maMongDoi, ket);
    }

    [Fact]
    public void GenerateNext_VuotQuaPadWidth_KhongBiCatBot()
    {
        var ket = MaCodeGenerator.GenerateNext(new[] { "LP99" }, "LP", 2);
        Assert.Equal("LP100", ket);
    }

    [Fact]
    public void GenerateNext_MaKhongPhaiSo_BiCoiLaKhongHopLe_KhongLamGayHam()
    {
        var existing = new[] { "LPxx", "LP01" };
        var ket = MaCodeGenerator.GenerateNext(existing, "LP", 2);
        Assert.Equal("LP02", ket);
    }
}
