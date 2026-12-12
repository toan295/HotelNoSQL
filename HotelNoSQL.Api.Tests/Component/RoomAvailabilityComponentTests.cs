using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.Tests.Component;

public class RoomAvailabilityComponentTests
{
    private static HotelNoSQLDbContext TaoContext(string dbName)
        => new(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(dbName).Options);

    private static async Task<(string dbName, HotelNoSQLDbContext context)> TaoContextCoDuLieuNenAsync()
    {
        var dbName = Guid.NewGuid().ToString();
        var context = TaoContext(dbName);
        context.LoaiPhongs.Add(new LoaiPhong { MaLoai = "LP01", TenLoai = "Standard", SoNguoiTieuChuan = 2, DonGia = 500_000m, PhuThu = 0 });
        context.Phongs.Add(new Phong { MaPhong = "P101", TenPhong = "101", Tang = 1, TinhTrang = TinhTrangPhong.VC, MaLoai = "LP01" });
        context.Khachs.Add(new Khach { MaKhach = "KH01", HoTen = "Nguyen Van A", SoDT = "0900000001" });
        await context.SaveChangesAsync();
        return (dbName, context);
    }


    [Fact]
    public async Task GetOccupiedRoomIdsAsync_DatPhongConHieuLuc_TrungKhoangNgay_PhongBiChiem()
    {
        var (dbName, seed) = await TaoContextCoDuLieuNenAsync();
        await using (seed)
        {
            seed.PhieuDatPhongs.Add(new PhieuDatPhong
            {
                MaPhieuDat = "PD01", MaKhach = "KH01", NgayDat = DateTime.Now,
                NgayDonDuKien = new DateOnly(2026, 10, 1), NgayTraDuKien = new DateOnly(2026, 10, 5),
                TienCoc = 0, TrangThai = TrangThaiPhieuDat.DA_XAC_NHAN, LoaiDatPhong = LoaiDatPhong.CA_NHAN
            });
            seed.ChiTietPhieuDats.Add(new ChiTietPhieuDat { MaPhieuDat = "PD01", MaPhong = "P101", SoLuong = 1, DonGiaApDung = 500_000m, ThanhTien = 2_000_000m });
            await seed.SaveChangesAsync();
        }

        await using var context = TaoContext(dbName);
        var ketQua = await RoomAvailability.GetOccupiedRoomIdsAsync(context, new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 3));

        Assert.Contains("P101", ketQua);
    }

    [Fact]
    public async Task GetOccupiedRoomIdsAsync_PhieuChoXacNhanChuaCoc_KhongGiuPhong()
    {
        var (dbName, seed) = await TaoContextCoDuLieuNenAsync();
        await using (seed)
        {
            seed.PhieuDatPhongs.Add(new PhieuDatPhong
            {
                MaPhieuDat = "PD09", MaKhach = "KH01", NgayDat = DateTime.Now,
                NgayDonDuKien = new DateOnly(2026, 10, 1), NgayTraDuKien = new DateOnly(2026, 10, 5),
                TienCoc = 1_000_000m, TrangThai = TrangThaiPhieuDat.CHO_XAC_NHAN, LoaiDatPhong = LoaiDatPhong.CA_NHAN
            });
            seed.ChiTietPhieuDats.Add(new ChiTietPhieuDat { MaPhieuDat = "PD09", MaPhong = "P101", SoLuong = 1, DonGiaApDung = 500_000m, ThanhTien = 2_000_000m });
            await seed.SaveChangesAsync();
        }

        await using var context = TaoContext(dbName);
        var ketQua = await RoomAvailability.GetOccupiedRoomIdsAsync(context, new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 3));

        Assert.DoesNotContain("P101", ketQua);
    }

    [Fact]
    public async Task GetOccupiedRoomIdsAsync_DatPhongDaHuy_KhongTinhLaBiChiem()
    {
        var (dbName, seed) = await TaoContextCoDuLieuNenAsync();
        await using (seed)
        {
            seed.PhieuDatPhongs.Add(new PhieuDatPhong
            {
                MaPhieuDat = "PD02", MaKhach = "KH01", NgayDat = DateTime.Now,
                NgayDonDuKien = new DateOnly(2026, 10, 1), NgayTraDuKien = new DateOnly(2026, 10, 5),
                TienCoc = 0, TrangThai = TrangThaiPhieuDat.DA_HUY, LoaiDatPhong = LoaiDatPhong.CA_NHAN
            });
            seed.ChiTietPhieuDats.Add(new ChiTietPhieuDat { MaPhieuDat = "PD02", MaPhong = "P101", SoLuong = 1, DonGiaApDung = 500_000m, ThanhTien = 2_000_000m });
            await seed.SaveChangesAsync();
        }

        await using var context = TaoContext(dbName);
        var ketQua = await RoomAvailability.GetOccupiedRoomIdsAsync(context, new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 3));

        Assert.DoesNotContain("P101", ketQua);
    }

    [Fact]
    public async Task GetOccupiedRoomIdsAsync_KhoangNgayKhongTrung_KhongBiChiem()
    {
        var (dbName, seed) = await TaoContextCoDuLieuNenAsync();
        await using (seed)
        {
            seed.PhieuDatPhongs.Add(new PhieuDatPhong
            {
                MaPhieuDat = "PD03", MaKhach = "KH01", NgayDat = DateTime.Now,
                NgayDonDuKien = new DateOnly(2026, 10, 1), NgayTraDuKien = new DateOnly(2026, 10, 3),
                TienCoc = 0, TrangThai = TrangThaiPhieuDat.DA_XAC_NHAN, LoaiDatPhong = LoaiDatPhong.CA_NHAN
            });
            seed.ChiTietPhieuDats.Add(new ChiTietPhieuDat { MaPhieuDat = "PD03", MaPhong = "P101", SoLuong = 1, DonGiaApDung = 500_000m, ThanhTien = 1_000_000m });
            await seed.SaveChangesAsync();
        }

        await using var context = TaoContext(dbName);
        var ketQua = await RoomAvailability.GetOccupiedRoomIdsAsync(context, new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 7));

        Assert.DoesNotContain("P101", ketQua);
    }

    [Fact]
    public async Task GetOccupiedRoomIdsAsync_KhachDangO_ChuaCoNgayTra_BiChiemChoCaTuongLai()
    {
        var (dbName, seed) = await TaoContextCoDuLieuNenAsync();
        await using (seed)
        {
            seed.PhieuDatPhongs.Add(new PhieuDatPhong
            {
                MaPhieuDat = "PD04", MaKhach = "KH01", NgayDat = DateTime.Now,
                NgayDonDuKien = new DateOnly(2026, 10, 1), NgayTraDuKien = new DateOnly(2026, 10, 3),
                TienCoc = 0, TrangThai = TrangThaiPhieuDat.DA_NHAN_PHONG, LoaiDatPhong = LoaiDatPhong.CA_NHAN
            });
            seed.PhieuNhanPhongs.Add(new PhieuNhanPhong { MaPhieuNhan = "PN04", MaPhieuDat = "PD04", NgayNhan = new DateTime(2026, 10, 1) });
            seed.ChiTietPhieuNhans.Add(new ChiTietPhieuNhan
            {
                MaPhieuNhan = "PN04", MaPhong = "P101", NgayNhan = new DateOnly(2026, 10, 1), NgayTra = null,
                SoNguoi = 2, DonGia = 500_000m, TienPhuThu = 0, TrangThai = TrangThaiChiTietPhieuNhan.DANG_O
            });
            await seed.SaveChangesAsync();
        }

        await using var context = TaoContext(dbName);
        var ketQua = await RoomAvailability.GetOccupiedRoomIdsAsync(context, new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12));

        Assert.Contains("P101", ketQua);
    }


    [Fact]
    public async Task EnsureFreeTodayAsync_PhongTrong_KhongNemLoi()
    {
        var (dbName, seed) = await TaoContextCoDuLieuNenAsync();
        await seed.DisposeAsync();

        await using var context = TaoContext(dbName);
        var ex = await Record.ExceptionAsync(() => RoomAvailability.EnsureFreeTodayAsync(context, "P101", new DateOnly(2026, 10, 1)));
        Assert.Null(ex);
    }

    [Fact]
    public async Task EnsureFreeTodayAsync_DangCoKhachO_NemApiException409()
    {
        var (dbName, seed) = await TaoContextCoDuLieuNenAsync();
        await using (seed)
        {
            seed.PhieuDatPhongs.Add(new PhieuDatPhong
            {
                MaPhieuDat = "PD05", MaKhach = "KH01", NgayDat = DateTime.Now,
                NgayDonDuKien = new DateOnly(2026, 10, 1), NgayTraDuKien = new DateOnly(2026, 10, 3),
                TienCoc = 0, TrangThai = TrangThaiPhieuDat.DA_NHAN_PHONG, LoaiDatPhong = LoaiDatPhong.CA_NHAN
            });
            seed.PhieuNhanPhongs.Add(new PhieuNhanPhong { MaPhieuNhan = "PN05", MaPhieuDat = "PD05", NgayNhan = new DateTime(2026, 10, 1) });
            seed.ChiTietPhieuNhans.Add(new ChiTietPhieuNhan
            {
                MaPhieuNhan = "PN05", MaPhong = "P101", NgayNhan = new DateOnly(2026, 10, 1), NgayTra = null,
                SoNguoi = 2, DonGia = 500_000m, TienPhuThu = 0, TrangThai = TrangThaiChiTietPhieuNhan.DANG_O
            });
            await seed.SaveChangesAsync();
        }

        await using var context = TaoContext(dbName);
        var ex = await Assert.ThrowsAsync<ApiException>(() => RoomAvailability.EnsureFreeTodayAsync(context, "P101", new DateOnly(2026, 10, 1)));
        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("ROOM_NOT_AVAILABLE", ex.Code);
    }

    [Fact]
    public async Task EnsureFreeTodayAsync_DaDuocDatChoHomNay_NemApiException409()
    {
        var (dbName, seed) = await TaoContextCoDuLieuNenAsync();
        await using (seed)
        {
            seed.PhieuDatPhongs.Add(new PhieuDatPhong
            {
                MaPhieuDat = "PD06", MaKhach = "KH01", NgayDat = DateTime.Now,
                NgayDonDuKien = new DateOnly(2026, 10, 1), NgayTraDuKien = new DateOnly(2026, 10, 3),
                TienCoc = 0, TrangThai = TrangThaiPhieuDat.DA_XAC_NHAN, LoaiDatPhong = LoaiDatPhong.CA_NHAN
            });
            seed.ChiTietPhieuDats.Add(new ChiTietPhieuDat { MaPhieuDat = "PD06", MaPhong = "P101", SoLuong = 1, DonGiaApDung = 500_000m, ThanhTien = 1_000_000m });
            await seed.SaveChangesAsync();
        }

        await using var context = TaoContext(dbName);
        var ex = await Assert.ThrowsAsync<ApiException>(() => RoomAvailability.EnsureFreeTodayAsync(context, "P101", new DateOnly(2026, 10, 1)));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task EnsureFreeTodayAsync_DatPhongChiTrongTuongLai_KhongNemLoiChoHomNay()
    {
        var (dbName, seed) = await TaoContextCoDuLieuNenAsync();
        await using (seed)
        {
            seed.PhieuDatPhongs.Add(new PhieuDatPhong
            {
                MaPhieuDat = "PD07", MaKhach = "KH01", NgayDat = DateTime.Now,
                NgayDonDuKien = new DateOnly(2026, 10, 10), NgayTraDuKien = new DateOnly(2026, 10, 12),
                TienCoc = 0, TrangThai = TrangThaiPhieuDat.DA_XAC_NHAN, LoaiDatPhong = LoaiDatPhong.CA_NHAN
            });
            seed.ChiTietPhieuDats.Add(new ChiTietPhieuDat { MaPhieuDat = "PD07", MaPhong = "P101", SoLuong = 1, DonGiaApDung = 500_000m, ThanhTien = 1_000_000m });
            await seed.SaveChangesAsync();
        }

        await using var context = TaoContext(dbName);
        var ex = await Record.ExceptionAsync(() => RoomAvailability.EnsureFreeTodayAsync(context, "P101", new DateOnly(2026, 10, 1)));
        Assert.Null(ex);
    }
}
