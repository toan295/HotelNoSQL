using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.Tests.Component;

public class ReceptionistComponentTests
{
    private static readonly DateOnly HomNay = DateOnly.FromDateTime(DateTime.Now);

    private static HotelNoSQLDbContext TaoContext(string dbName)
        => new(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(dbName).Options);

    private static async Task<(string Db, HotelNoSQLDbContext Ctx)> TaoDuLieuAsync()
    {
        var db = Guid.NewGuid().ToString();
        var c = TaoContext(db);
        c.LoaiPhongs.Add(new LoaiPhong { MaLoai = "LP01", TenLoai = "Standard", SoNguoiTieuChuan = 2, DonGia = 500_000m, PhuThu = 0 });
        foreach (var (ma, tt) in new[] { ("P101", TinhTrangPhong.VC), ("P102", TinhTrangPhong.VD), ("P103", TinhTrangPhong.OOO), ("P104", TinhTrangPhong.OC), ("P105", TinhTrangPhong.VC) })
            c.Phongs.Add(new Phong { MaPhong = ma, TenPhong = ma[1..], Tang = 1, TinhTrang = tt, MaLoai = "LP01" });
        c.Khachs.Add(new Khach { MaKhach = "KH01", HoTen = "Nguyen Van A", SoDT = "0900000001", CCCD = "079200001234" });
        c.Khachs.Add(new Khach { MaKhach = "KH02", HoTen = "Tran Thi B", SoDT = "0900000002" });
        await c.SaveChangesAsync();
        return (db, c);
    }


    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("12", "**")]
    [InlineData("1234", "****")]
    [InlineData("12345", "*2345")]
    [InlineData("079200001234", "********1234")]
    public void CheCccd_ChiGiuBonKyTuCuoi(string? vao, string? ra) => Assert.Equal(ra, GuestService.CheCccd(vao));


    [Fact]
    public async Task GetOccupiedRoomIdsAsync_PhieuDaTraPhong_KhongConGiuPhongSauKhiTra()
    {
        var (db, seed) = await TaoDuLieuAsync();
        await using (seed)
        {
            seed.PhieuDatPhongs.Add(new PhieuDatPhong
            {
                MaPhieuDat = "PD01", MaKhach = "KH01", NgayDat = DateTime.Now, NgayDonDuKien = HomNay, NgayTraDuKien = HomNay.AddDays(3),
                TienCoc = 0, TrangThai = TrangThaiPhieuDat.DA_TRA_PHONG, LoaiDatPhong = LoaiDatPhong.CA_NHAN
            });
            seed.ChiTietPhieuDats.Add(new ChiTietPhieuDat { MaPhieuDat = "PD01", MaPhong = "P101", SoLuong = 1, DonGiaApDung = 500_000m, ThanhTien = 1_500_000m });
            seed.PhieuNhanPhongs.Add(new PhieuNhanPhong { MaPhieuNhan = "CI01", MaPhieuDat = "PD01", MaKhach = "KH01", NgayNhan = DateTime.Now });
            seed.ChiTietPhieuNhans.Add(new ChiTietPhieuNhan
            {
                MaPhieuNhan = "CI01", MaPhong = "P101", NgayNhan = HomNay, NgayTra = HomNay, NgayTraDuKien = HomNay.AddDays(3),
                SoNguoi = 2, DonGia = 500_000m, TrangThai = TrangThaiChiTietPhieuNhan.DA_TRA_PHONG
            });
            await seed.SaveChangesAsync();
        }

        await using var c = TaoContext(db);
        Assert.DoesNotContain("P101", await RoomAvailability.GetOccupiedRoomIdsAsync(c, HomNay.AddDays(1), HomNay.AddDays(2)));
    }


    private sealed class QuyenGia : IPermissionService
    {
        private readonly HashSet<string> _coQuyen;
        public QuyenGia(params string[] coQuyen) => _coQuyen = coQuyen.ToHashSet();
        public Task<HotelNoSQL.Api.DTOs.Roles.MyPermissionsDto> GetForRoleAsync(string vaiTro) => throw new NotSupportedException();
        public Task<HotelNoSQL.Api.DTOs.Roles.MyPermissionsDto> GetForAccountAsync(string tenDN) => throw new NotSupportedException();
        public Task<bool> CoQuyenAsync(string tenDN, params string[] quyen) => Task.FromResult(quyen.Any(_coQuyen.Contains));
    }

    private sealed class KiemToanGia : HotelNoSQL.Api.Auditing.IAuditTrail
    {
        public string? TenDN => "test";
        public string? DiaChiIP => null;
        public bool DaGhi => false;
        public string? LyDoTinhTrangPhong { get; set; }
        public void Ghi(string hanhDong, string? doiTuong = null, string? chiTiet = null) { }
    }

    [Fact]
    public async Task RoomService_KhongCoQuyenKhoaMo_KhongDuocDuaPhongVaoHoacRaKhoiBaoTri()
    {
        var (db, seed) = await TaoDuLieuAsync();
        await using var _ = seed;
        await using var c = TaoContext(db);
        var chiDon = new RoomService(c, new KiemToanGia(), new QuyenGia("DOI_TINH_TRANG_PHONG", "XAC_NHAN_DON_PHONG"));
        Assert.Equal("CAN_QUYEN_KHOA_MO_PHONG", (await Assert.ThrowsAsync<ApiException>(() => chiDon.UpdateStatusAsync("P102", "OOO", "Hỏng", "bp"))).Code);
        Assert.Equal("CAN_QUYEN_KHOA_MO_PHONG", (await Assert.ThrowsAsync<ApiException>(() => chiDon.UpdateStatusAsync("P103", "VD", null, "bp"))).Code);
        Assert.Equal("VC", (await chiDon.UpdateStatusAsync("P102", "VC", null, "bp")).TinhTrang);
    }

    [Fact]
    public async Task RoomService_CoQuyenXacNhanDon_DuocDatVc()
    {
        var (db, seed) = await TaoDuLieuAsync();
        await using var _ = seed;
        await using var c = TaoContext(db);
        var buongPhong = new RoomService(c, new KiemToanGia(), new QuyenGia("DOI_TINH_TRANG_PHONG", "XAC_NHAN_DON_PHONG"));
        Assert.Equal("VC", (await buongPhong.UpdateStatusAsync("P102", "VC", "Đã dọn", "buongphong")).TinhTrang);
        Assert.Equal("VI", (await buongPhong.UpdateStatusAsync("P102", "VI", null, "buongphong")).TinhTrang);
    }


}
