using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.Tests.Component;

public class FolioCalculatorTests
{
    private static HotelNoSQLDbContext TaoContext(string dbName)
        => new(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(dbName).Options);

    private static async Task<string> SeedCoBanAsync(
        DateOnly ngayNhan, DateOnly? ngayTra, int soNguoi, decimal donGia, decimal tienPhuThu,
        decimal soNguoiTieuChuan_PhuThu = 100000, int soNguoiTieuChuan = 2,
        decimal tienCoc = 0, string maPhieuNhan = "PN01")
    {
        var dbName = Guid.NewGuid().ToString();
        await using var context = TaoContext(dbName);

        context.LoaiPhongs.Add(new LoaiPhong { MaLoai = "LP01", TenLoai = "Standard", SoNguoiTieuChuan = soNguoiTieuChuan, DonGia = donGia, PhuThu = soNguoiTieuChuan_PhuThu });
        context.Phongs.Add(new Phong { MaPhong = "P101", TenPhong = "101", Tang = 1, TinhTrang = TinhTrangPhong.OC, MaLoai = "LP01" });
        context.Khachs.Add(new Khach { MaKhach = "KH01", HoTen = "Nguyen Van A", SoDT = "0900000001" });
        context.PhieuDatPhongs.Add(new PhieuDatPhong
        {
            MaPhieuDat = "PD01",
            MaKhach = "KH01",
            NgayDat = DateTime.Now,
            NgayDonDuKien = ngayNhan,
            NgayTraDuKien = ngayTra ?? ngayNhan.AddDays(1),
            TienCoc = tienCoc,
            TrangThai = TrangThaiPhieuDat.DA_NHAN_PHONG,
            LoaiDatPhong = LoaiDatPhong.CA_NHAN
        });
        context.PhieuNhanPhongs.Add(new PhieuNhanPhong { MaPhieuNhan = maPhieuNhan, MaPhieuDat = "PD01", NgayNhan = ngayNhan.ToDateTime(TimeOnly.MinValue) });
        context.ChiTietPhieuNhans.Add(new ChiTietPhieuNhan
        {
            MaPhieuNhan = maPhieuNhan,
            MaPhong = "P101",
            NgayNhan = ngayNhan,
            NgayTra = ngayTra,
            SoNguoi = soNguoi,
            DonGia = donGia,
            TienPhuThu = tienPhuThu,
            TrangThai = ngayTra is null ? TrangThaiChiTietPhieuNhan.DANG_O : TrangThaiChiTietPhieuNhan.DA_TRA_PHONG
        });

        await context.SaveChangesAsync();
        return dbName;
    }

    [Fact]
    public async Task ComputeAsync_1PhongNhieuDem_KhongPhuThu_TinhDungTienPhong()
    {
        var dbName = await SeedCoBanAsync(
            ngayNhan: new DateOnly(2026, 9, 20), ngayTra: new DateOnly(2026, 9, 23),
            soNguoi: 2, donGia: 500_000m, tienPhuThu: 0);

        await using var context = TaoContext(dbName);
        var folio = await FolioCalculator.ComputeAsync(context, "PN01", new DateOnly(2026, 9, 24));

        Assert.Equal(1_500_000m, folio.TienPhong);
        Assert.Equal(0m, folio.PhuThu);
        Assert.Equal(0m, folio.TienDichVu);
        Assert.Equal(1_500_000m, folio.TongCong);
        Assert.Equal(1_500_000m, folio.ConPhaiThu);
        Assert.Single(folio.Lines, l => l.Loai == LoaiKhoanMuc.TIEN_PHONG);
    }

    [Fact]
    public async Task ComputeAsync_VuotSoNguoiTieuChuan_TinhPhuThuTheoDem()
    {
        var dbName = await SeedCoBanAsync(
            ngayNhan: new DateOnly(2026, 9, 20), ngayTra: new DateOnly(2026, 9, 22),
            soNguoi: 4, donGia: 500_000m, tienPhuThu: 0,
            soNguoiTieuChuan_PhuThu: 100_000m, soNguoiTieuChuan: 2);

        await using var context = TaoContext(dbName);
        var folio = await FolioCalculator.ComputeAsync(context, "PN01", new DateOnly(2026, 9, 24));

        Assert.Equal(1_000_000m, folio.TienPhong);
        Assert.Equal(400_000m, folio.PhuThu);
        Assert.Equal(1_400_000m, folio.TongCong);
        Assert.Contains(folio.Lines, l => l.Loai == LoaiKhoanMuc.PHU_THU && l.ThanhTien == 400_000m);
    }

    [Fact]
    public async Task ComputeAsync_PhuThuTraPhongTre_CongThemVaoPhuThu()
    {
        var dbName = await SeedCoBanAsync(
            ngayNhan: new DateOnly(2026, 9, 20), ngayTra: new DateOnly(2026, 9, 21),
            soNguoi: 2, donGia: 400_000m, tienPhuThu: 150_000m);

        await using var context = TaoContext(dbName);
        var folio = await FolioCalculator.ComputeAsync(context, "PN01", new DateOnly(2026, 9, 24));

        Assert.Equal(400_000m, folio.TienPhong);
        Assert.Equal(150_000m, folio.PhuThu);
        Assert.Equal(550_000m, folio.TongCong);
        Assert.Contains(folio.Lines, l => l.Loai == LoaiKhoanMuc.PHU_THU && l.MoTa.Contains("trễ giờ"));
    }

    [Fact]
    public async Task ComputeAsync_CoDichVu_TinhDungTongTienDichVuVaDonGiaTrenLine()
    {
        var dbName = await SeedCoBanAsync(
            ngayNhan: new DateOnly(2026, 9, 20), ngayTra: new DateOnly(2026, 9, 21),
            soNguoi: 2, donGia: 300_000m, tienPhuThu: 0);

        await using (var context = TaoContext(dbName))
        {
            context.DichVus.Add(new DichVu { MaDV = "DV01", TenDV = "Giặt ủi", GiaDV = 30_000m, DonViTinh = "kg" });
            context.ChiTietSuDungDVs.Add(new ChiTietSuDungDV
            {
                MaPhieuNhan = "PN01",
                MaDV = "DV01",
                SoLuong = 3,
                NgaySuDung = new DateTime(2026, 9, 20),
                ThanhTien = 90_000m
            });
            await context.SaveChangesAsync();
        }

        await using var actContext = TaoContext(dbName);
        var folio = await FolioCalculator.ComputeAsync(actContext, "PN01", new DateOnly(2026, 9, 24));

        Assert.Equal(90_000m, folio.TienDichVu);
        Assert.Equal(390_000m, folio.TongCong);
        Assert.Contains(folio.Lines, l => l.Loai == LoaiKhoanMuc.DICH_VU && l.SoLuong == 3 && l.DonGia == 30_000m && l.ThanhTien == 90_000m);
    }

    [Fact]
    public async Task ComputeAsync_KhuyenMaiVuotTienPhong_BiGioiHanBangTienPhong()
    {
        var dbName = await SeedCoBanAsync(
            ngayNhan: new DateOnly(2026, 9, 20), ngayTra: new DateOnly(2026, 9, 22),
            soNguoi: 2, donGia: 500_000m, tienPhuThu: 0);

        await using (var context = TaoContext(dbName))
        {
            context.KhuyenMais.Add(new KhuyenMai { MaKM = "KM01", TenKM = "Uu dai", LoaiKM = LoaiKhuyenMai.SO_TIEN_CO_DINH, NgayBatDau = new DateOnly(2026, 1, 1), NgayKetThuc = new DateOnly(2026, 12, 31) });
            context.ChiTietKhuyenMais.Add(new ChiTietKhuyenMai { MaPhieuDat = "PD01", MaKM = "KM01", TongKhuyenMai = 2_000_000m });
            await context.SaveChangesAsync();
        }

        await using var actContext = TaoContext(dbName);
        var folio = await FolioCalculator.ComputeAsync(actContext, "PN01", new DateOnly(2026, 9, 24));

        Assert.Equal(1_000_000m, folio.TienPhong);
        Assert.Equal(1_000_000m, folio.TongKhuyenMai);
        Assert.Equal(0m, folio.ConPhaiThu);
        Assert.Contains(folio.Lines, l => l.Loai == LoaiKhoanMuc.KHUYEN_MAI && l.ThanhTien == -1_000_000m);
    }

    private static async Task<string> SeedKhuyenMaiCoDieuKienAsync(DateOnly ngayTra, int? soDemToiThieu, decimal? tongTienToiThieu)
    {
        var dbName = await SeedCoBanAsync(ngayNhan: new DateOnly(2026, 9, 20), ngayTra: ngayTra, soNguoi: 2, donGia: 500_000m, tienPhuThu: 0);
        await using var context = TaoContext(dbName);
        context.KhuyenMais.Add(new KhuyenMai
        {
            MaKM = "KM01", TenKM = "O 3 dem giam 10%", LoaiKM = LoaiKhuyenMai.SO_TIEN_CO_DINH, NgayBatDau = new DateOnly(2026, 1, 1), NgayKetThuc = new DateOnly(2026, 12, 31),
            SoDemToiThieu = soDemToiThieu, TongTienToiThieu = tongTienToiThieu
        });
        context.ChiTietKhuyenMais.Add(new ChiTietKhuyenMai { MaPhieuDat = "PD01", MaKM = "KM01", TongKhuyenMai = 100_000m });
        await context.SaveChangesAsync();
        return dbName;
    }

    [Fact]
    public async Task ComputeAsync_TraPhongCuoi_OItHonSoDemToiThieu_MatKhuyenMaiVaCoGhiChu()
    {
        var dbName = await SeedKhuyenMaiCoDieuKienAsync(new DateOnly(2026, 9, 22), soDemToiThieu: 3, tongTienToiThieu: null);
        await using var context = TaoContext(dbName);
        var folio = await FolioCalculator.ComputeAsync(context, "PN01", new DateOnly(2026, 9, 24), chotLuuTru: true);

        Assert.Equal(0m, folio.TongKhuyenMai);
        Assert.DoesNotContain(folio.Lines, l => l.Loai == LoaiKhoanMuc.KHUYEN_MAI);
        Assert.Contains("O 3 dem giam 10%", folio.GhiChuKhuyenMai);
        Assert.Contains("tối thiểu 3 đêm", folio.GhiChuKhuyenMai);
    }

    [Fact]
    public async Task ComputeAsync_ChuaChotLuuTru_OItHonSoDemToiThieu_VanGiuKhuyenMai()
    {
        var dbName = await SeedKhuyenMaiCoDieuKienAsync(new DateOnly(2026, 9, 22), soDemToiThieu: 3, tongTienToiThieu: null);
        await using var context = TaoContext(dbName);
        var folio = await FolioCalculator.ComputeAsync(context, "PN01", new DateOnly(2026, 9, 24));

        Assert.Equal(100_000m, folio.TongKhuyenMai);
        Assert.Null(folio.GhiChuKhuyenMai);
    }

    [Fact]
    public async Task ComputeAsync_TraPhongCuoi_ODuSoDemToiThieu_GiuKhuyenMai()
    {
        var dbName = await SeedKhuyenMaiCoDieuKienAsync(new DateOnly(2026, 9, 23), soDemToiThieu: 3, tongTienToiThieu: 1_500_000m);
        await using var context = TaoContext(dbName);
        var folio = await FolioCalculator.ComputeAsync(context, "PN01", new DateOnly(2026, 9, 24), chotLuuTru: true);

        Assert.Equal(100_000m, folio.TongKhuyenMai);
        Assert.Null(folio.GhiChuKhuyenMai);
    }

    [Fact]
    public async Task ComputeAsync_TraPhongCuoi_TienPhongThucTeDuoiMucToiThieu_MatKhuyenMai()
    {
        var dbName = await SeedKhuyenMaiCoDieuKienAsync(new DateOnly(2026, 9, 22), soDemToiThieu: null, tongTienToiThieu: 1_500_000m);
        await using var context = TaoContext(dbName);
        var folio = await FolioCalculator.ComputeAsync(context, "PN01", new DateOnly(2026, 9, 24), chotLuuTru: true);

        Assert.Equal(0m, folio.TongKhuyenMai);
        Assert.Contains("tiền phòng thực tế thấp hơn mức tối thiểu", folio.GhiChuKhuyenMai);
    }

    [Fact]
    public async Task ComputeAsync_CocVuotTongCong_ConPhaiThuKhongAmDuoi0()
    {
        var dbName = await SeedCoBanAsync(
            ngayNhan: new DateOnly(2026, 9, 20), ngayTra: new DateOnly(2026, 9, 21),
            soNguoi: 2, donGia: 1_000_000m, tienPhuThu: 0, tienCoc: 2_000_000m);

        await using var context = TaoContext(dbName);
        var folio = await FolioCalculator.ComputeAsync(context, "PN01", new DateOnly(2026, 9, 24));

        Assert.Equal(1_000_000m, folio.TongCong);
        Assert.Equal(2_000_000m, folio.TienDaCoc);
        Assert.Equal(0m, folio.ConPhaiThu);
    }

    [Fact]
    public async Task ComputeAsync_PhongDaDoiDiCungNgay_KhongTinhDemNaoChoPhongCu()
    {
        var dbName = await SeedCoBanAsync(
            ngayNhan: new DateOnly(2026, 9, 20), ngayTra: new DateOnly(2026, 9, 20),
            soNguoi: 2, donGia: 500_000m, tienPhuThu: 0);

        await using (var context = TaoContext(dbName))
        {
            context.Phongs.Add(new Phong { MaPhong = "P102", TenPhong = "102", Tang = 1, TinhTrang = TinhTrangPhong.OC, MaLoai = "LP01" });
            context.PhieuDoiPhongs.Add(new PhieuDoiPhong
            {
                MaPhieuDoi = "PDoi01",
                MaPhieuNhan = "PN01",
                MaPhongCu = "P101",
                MaPhongMoi = "P102",
                NgayDoi = new DateTime(2026, 9, 20),
                ChenhLechGia = 0
            });
            await context.SaveChangesAsync();
        }

        await using var actContext = TaoContext(dbName);
        var folio = await FolioCalculator.ComputeAsync(actContext, "PN01", new DateOnly(2026, 9, 24));

        Assert.Equal(0m, folio.TienPhong);
        Assert.DoesNotContain(folio.Lines, l => l.Loai == LoaiKhoanMuc.TIEN_PHONG);
    }

    [Fact]
    public async Task ComputeAsync_KhongTonTaiPhieuNhan_NemApiException404()
    {
        var dbName = await SeedCoBanAsync(
            ngayNhan: new DateOnly(2026, 9, 20), ngayTra: new DateOnly(2026, 9, 21),
            soNguoi: 2, donGia: 500_000m, tienPhuThu: 0);

        await using var context = TaoContext(dbName);
        var ex = await Assert.ThrowsAsync<ApiException>(() => FolioCalculator.ComputeAsync(context, "KHONG_TON_TAI", new DateOnly(2026, 9, 24)));
        Assert.Equal(404, ex.StatusCode);
        Assert.Equal("KHONG_TIM_THAY_LUOT_LUU_TRU", ex.Code);
    }
}
