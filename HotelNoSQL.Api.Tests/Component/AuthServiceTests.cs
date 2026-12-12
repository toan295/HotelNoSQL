using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HotelNoSQL.Api.Tests.Component;

public class AuthServiceTests
{
    private sealed class FakeTokenService : ITokenService
    {
        public string GenerateAccessToken(TaiKhoan taiKhoan, string vaiTro) => $"fake-access-token-{taiKhoan.TenDN}";
        public string GenerateRefreshToken() => "fake-refresh-token";
        public int AccessTokenExpiryMinutes => 60;
        public int RefreshTokenExpiryDays => 7;
    }

    private static HotelNoSQLDbContext TaoContext(string dbName)
        => new(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(dbName).Options);

    private static async Task<string> SeedTaiKhoanAsync(string tenDN, string matKhauTho, TrangThaiTaiKhoan trangThai, int soLanDangNhapSai)
    {
        var dbName = Guid.NewGuid().ToString();
        await using var context = TaoContext(dbName);

        context.Khachs.Add(new Khach { MaKhach = "KH01", HoTen = "Nguyen Van A", SoDT = tenDN });
        context.TaiKhoans.Add(new TaiKhoan
        {
            TenDN = tenDN,
            MatKhau = BCrypt.Net.BCrypt.HashPassword(matKhauTho),
            LoaiTaiKhoan = LoaiTaiKhoan.KHACH_HANG,
            MaKhach = "KH01",
            TrangThai = trangThai,
            SoLanDangNhapSai = soLanDangNhapSai
        });
        await context.SaveChangesAsync();
        return dbName;
    }

    [Fact]
    public async Task LoginAsync_MatKhauDung_TaiKhoanHoatDong_DangNhapThanhCong_VaResetSoLanSai()
    {
        var dbName = await SeedTaiKhoanAsync("0900000001", "MatKhauDung123", TrangThaiTaiKhoan.HOAT_DONG, soLanDangNhapSai: 3);

        await using var context = TaoContext(dbName);
        var service = new AuthService(context, new FakeTokenService(), NullLogger<AuthService>.Instance);

        var ket = await service.LoginAsync(new LoginRequest { TenDangNhap = "0900000001", MatKhau = "MatKhauDung123" });

        Assert.NotNull(ket.AccessToken);
        Assert.NotNull(ket.RefreshToken);

        await using var kiemTra = TaoContext(dbName);
        var taiKhoan = await kiemTra.TaiKhoans.AsNoTracking().FirstAsync(x => x.TenDN == "0900000001");
        Assert.Equal(0, taiKhoan.SoLanDangNhapSai);
        Assert.Equal(TrangThaiTaiKhoan.HOAT_DONG, taiKhoan.TrangThai);
    }

    [Fact]
    public async Task LoginAsync_MatKhauSai_ChuaChamNguong_TangSoLanSai_VaNemApiException401()
    {
        var dbName = await SeedTaiKhoanAsync("0900000002", "MatKhauDung123", TrangThaiTaiKhoan.HOAT_DONG, soLanDangNhapSai: 2);

        await using var context = TaoContext(dbName);
        var service = new AuthService(context, new FakeTokenService(), NullLogger<AuthService>.Instance);

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            service.LoginAsync(new LoginRequest { TenDangNhap = "0900000002", MatKhau = "SaiRoi" }));
        Assert.Equal(401, ex.StatusCode);
        Assert.Equal("SAI_TAI_KHOAN_MAT_KHAU", ex.Code);

        await using var kiemTra = TaoContext(dbName);
        var taiKhoan = await kiemTra.TaiKhoans.AsNoTracking().FirstAsync(x => x.TenDN == "0900000002");
        Assert.Equal(3, taiKhoan.SoLanDangNhapSai);
        Assert.Equal(TrangThaiTaiKhoan.HOAT_DONG, taiKhoan.TrangThai);
    }

    [Fact]
    public async Task LoginAsync_MatKhauSaiLanThu5_TuDongKhoaTaiKhoan_NemApiException423()
    {
        var dbName = await SeedTaiKhoanAsync("0900000003", "MatKhauDung123", TrangThaiTaiKhoan.HOAT_DONG, soLanDangNhapSai: 4);

        await using var context = TaoContext(dbName);
        var service = new AuthService(context, new FakeTokenService(), NullLogger<AuthService>.Instance);

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            service.LoginAsync(new LoginRequest { TenDangNhap = "0900000003", MatKhau = "SaiRoi" }));
        Assert.Equal(423, ex.StatusCode);
        Assert.Equal("TAI_KHOAN_BI_KHOA", ex.Code);

        await using var kiemTra = TaoContext(dbName);
        var taiKhoan = await kiemTra.TaiKhoans.AsNoTracking().FirstAsync(x => x.TenDN == "0900000003");
        Assert.Equal(5, taiKhoan.SoLanDangNhapSai);
        Assert.Equal(TrangThaiTaiKhoan.BI_KHOA, taiKhoan.TrangThai);
    }

    [Fact]
    public async Task LoginAsync_TaiKhoanDaBiKhoa_MatKhauDung_VanBiTuChoi_KhongCoCoChoMoKhoa()
    {
        var dbName = await SeedTaiKhoanAsync("0900000004", "MatKhauDung123", TrangThaiTaiKhoan.BI_KHOA, soLanDangNhapSai: 5);

        await using var context = TaoContext(dbName);
        var service = new AuthService(context, new FakeTokenService(), NullLogger<AuthService>.Instance);

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            service.LoginAsync(new LoginRequest { TenDangNhap = "0900000004", MatKhau = "MatKhauDung123" }));
        Assert.Equal(423, ex.StatusCode);
        Assert.Equal("TAI_KHOAN_BI_KHOA", ex.Code);
    }

    [Fact]
    public async Task LoginAsync_TenDangNhapKhongTonTai_NemApiException401_KhongLoRaTaiKhoanKhongTonTai()
    {
        var dbName = await SeedTaiKhoanAsync("0900000005", "MatKhauDung123", TrangThaiTaiKhoan.HOAT_DONG, soLanDangNhapSai: 0);

        await using var context = TaoContext(dbName);
        var service = new AuthService(context, new FakeTokenService(), NullLogger<AuthService>.Instance);

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            service.LoginAsync(new LoginRequest { TenDangNhap = "KHONG_TON_TAI", MatKhau = "GiCungDuoc" }));
        Assert.Equal(401, ex.StatusCode);
        Assert.Equal("SAI_TAI_KHOAN_MAT_KHAU", ex.Code);
    }
}
