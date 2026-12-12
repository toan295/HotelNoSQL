using System.Net;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Reports;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerReportTests : ManagerTestBase
{
    public ManagerReportTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private static DateOnly Ngay(int offset) => HomNay.AddDays(offset);
    private static DateTime Luc(int offset, int gio, int phut = 0) => Ngay(offset).ToDateTime(new TimeOnly(gio, phut));
    private static string Q(DateOnly from, DateOnly to) => $"from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";

    private sealed record LichSuGiaLap(string MaLoai, string R1, string R2, string R3, string MaKhach, string MaHDNo, string HauTo);

    private async Task<LichSuGiaLap> DungLichSuAsync(string ten, string phongA, string phongB, string phongC, string soDT, int goc)
    {
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync($"MGR KPI {ten}", 600_000m, phongA, phongB, phongC);
        var maKhach = await TaoKhachAsync(AuthLeTan, soDT);
        var hauTo = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        string Ma(string tienTo) => $"{tienTo}{hauTo}";
        var (r1, r2, r3) = (phongs[0], phongs[1], phongs[2]);

        await SuaCsdlAsync(async db =>
        {
            var a = new PhieuDatPhong
            {
                MaPhieuDat = Ma("BKA"), MaKhach = maKhach, NgayDat = Luc(goc, 9), NgayDonDuKien = Ngay(goc), NgayTraDuKien = Ngay(goc + 2), TienCoc = 500_000m,
                TrangThai = TrangThaiPhieuDat.DA_NHAN_PHONG, LoaiDatPhong = LoaiDatPhong.CA_NHAN, NguonDat = NguonDatPhong.WEBSITE
            };
            a.ChiTietPhieuDats.Add(new ChiTietPhieuDat { MaPhieuDat = a.MaPhieuDat, MaPhong = r1, SoLuong = 1, DonGiaApDung = 600_000m, ThanhTien = 1_200_000m });
            var nhanA = new PhieuNhanPhong { MaPhieuNhan = Ma("CIA"), MaPhieuDat = a.MaPhieuDat, MaKhach = maKhach, NgayNhan = Luc(goc, 14) };
            nhanA.ChiTietPhieuNhans.Add(new ChiTietPhieuNhan { MaPhieuNhan = nhanA.MaPhieuNhan, MaPhong = r1, NgayNhan = Ngay(goc), NgayTra = Ngay(goc + 2), SoNguoi = 2, DonGia = 600_000m, TrangThai = TrangThaiChiTietPhieuNhan.DA_TRA_PHONG });
            nhanA.ChiTietSuDungDVs.Add(new ChiTietSuDungDV { MaPhieuNhan = nhanA.MaPhieuNhan, MaDV = "DV01", SoLuong = 2, ThanhTien = 70_000m, NgaySuDung = Luc(goc + 1, 11) });
            var hdA = new HoaDon
            {
                MaHD = Ma("HDA"), MaPhieuNhan = nhanA.MaPhieuNhan, MaNV = "NV02", NgayLap = Luc(goc + 2, 11), TienPhong = 1_200_000m, TienDV = 70_000m, PhuThu = 0, TienDaCoc = 500_000m,
                TongTien = 770_000m, HinhThucThanhToan = HinhThucThanhToan.TIEN_MAT, TrangThaiThanhToan = TrangThaiThanhToan.DA_THANH_TOAN
            };
            hdA.ChiTietHoaDons.Add(new ChiTietHoaDon { MaHD = hdA.MaHD, LoaiKhoanMuc = LoaiKhoanMuc.TIEN_PHONG, MoTa = "Tiền phòng A x2 đêm", SoLuong = 2, DonGia = 600_000m, ThanhTien = 1_200_000m });
            hdA.ChiTietHoaDons.Add(new ChiTietHoaDon { MaHD = hdA.MaHD, LoaiKhoanMuc = LoaiKhoanMuc.DICH_VU, MoTa = "Giặt ủi", SoLuong = 2, DonGia = 35_000m, ThanhTien = 70_000m });
            hdA.ChiTietThanhToans.Add(new ChiTietThanhToan { MaHD = hdA.MaHD, HinhThucThanhToan = HinhThucThanhToan.TIEN_MAT, SoTien = 770_000m, ThoiGianThanhToan = Luc(goc + 2, 11, 5), MaTaiKhoanThuNgan = "NV02" });
            nhanA.HoaDons.Add(hdA);

            var nhanB = new PhieuNhanPhong { MaPhieuNhan = Ma("CIB"), MaKhach = maKhach, NgayNhan = Luc(goc + 1, 15) };
            nhanB.ChiTietPhieuNhans.Add(new ChiTietPhieuNhan { MaPhieuNhan = nhanB.MaPhieuNhan, MaPhong = r2, NgayNhan = Ngay(goc + 1), NgayTra = Ngay(goc + 2), SoNguoi = 1, DonGia = 500_000m, TrangThai = TrangThaiChiTietPhieuNhan.DA_TRA_PHONG });
            var hdB = new HoaDon
            {
                MaHD = Ma("HDB"), MaPhieuNhan = nhanB.MaPhieuNhan, MaNV = "NV02", NgayLap = Luc(goc + 2, 12), TienPhong = 500_000m, TienDV = 0, PhuThu = 0, TienDaCoc = 0,
                TongTien = 500_000m, HinhThucThanhToan = HinhThucThanhToan.TIEN_MAT, TrangThaiThanhToan = TrangThaiThanhToan.DA_THANH_TOAN
            };
            hdB.ChiTietHoaDons.Add(new ChiTietHoaDon { MaHD = hdB.MaHD, LoaiKhoanMuc = LoaiKhoanMuc.TIEN_PHONG, MoTa = "Tiền phòng B x1 đêm", SoLuong = 1, DonGia = 500_000m, ThanhTien = 500_000m });
            hdB.ChiTietThanhToans.Add(new ChiTietThanhToan { MaHD = hdB.MaHD, HinhThucThanhToan = HinhThucThanhToan.TIEN_MAT, SoTien = 300_000m, ThoiGianThanhToan = Luc(goc + 2, 12, 5), MaTaiKhoanThuNgan = "NV02" });
            hdB.ChiTietThanhToans.Add(new ChiTietThanhToan { MaHD = hdB.MaHD, HinhThucThanhToan = HinhThucThanhToan.CHUYEN_KHOAN, SoTien = 200_000m, ThoiGianThanhToan = Luc(goc + 2, 12, 20), MaTaiKhoanThuNgan = "NV02", MaGiaoDich = Ma("MGR") });
            nhanB.HoaDons.Add(hdB);

            var c = new PhieuDatPhong
            {
                MaPhieuDat = Ma("BKC"), MaKhach = maKhach, NgayDat = Luc(goc, 10), NgayDonDuKien = Ngay(goc + 40), NgayTraDuKien = Ngay(goc + 41), TienCoc = 300_000m,
                TrangThai = TrangThaiPhieuDat.DA_HUY, LoaiDatPhong = LoaiDatPhong.DOAN, NguonDat = NguonDatPhong.WEBSITE,
                NgayHuy = Luc(goc + 1, 10), LyDoHuy = "Khách đổi lịch", HuyBoi = "letan", SoTienHoanCoc = 300_000m
            };
            c.ChiTietPhieuDats.Add(new ChiTietPhieuDat { MaPhieuDat = c.MaPhieuDat, MaPhong = r3, SoLuong = 1, DonGiaApDung = 600_000m, ThanhTien = 600_000m });
            var d = new PhieuDatPhong
            {
                MaPhieuDat = Ma("BKD"), MaKhach = maKhach, NgayDat = Luc(goc, 11), NgayDonDuKien = Ngay(goc), NgayTraDuKien = Ngay(goc + 1), TienCoc = 200_000m,
                TrangThai = TrangThaiPhieuDat.KHONG_DEN, LoaiDatPhong = LoaiDatPhong.CA_NHAN, NguonDat = NguonDatPhong.QUAY_LE_TAN,
                NgayHuy = Luc(goc + 1, 9), LyDoHuy = "Khách không đến", HuyBoi = "letan", TienCocGiuLai = 200_000m
            };
            d.ChiTietPhieuDats.Add(new ChiTietPhieuDat { MaPhieuDat = d.MaPhieuDat, MaPhong = r3, SoLuong = 1, DonGiaApDung = 400_000m, ThanhTien = 400_000m });

            var ls = new[]
            {
                new LichSuTinhTrangPhong { MaPhong = r3, TuTinhTrang = TinhTrangPhong.VC, DenTinhTrang = TinhTrangPhong.OOO, ThoiGian = Luc(goc, 8), MaTaiKhoan = "quanly", LyDo = "Máy lạnh hỏng" },
                new LichSuTinhTrangPhong { MaPhong = r3, TuTinhTrang = TinhTrangPhong.OOO, DenTinhTrang = TinhTrangPhong.VD, ThoiGian = Luc(goc + 1, 8), MaTaiKhoan = "quanly", LyDo = "Đã sửa xong" },
                new LichSuTinhTrangPhong { MaPhong = r3, TuTinhTrang = TinhTrangPhong.VD, DenTinhTrang = TinhTrangPhong.VC, ThoiGian = Luc(goc + 1, 11), MaTaiKhoan = "buongphong", LyDo = "Dọn xong" }
            };

            var nhanE = new PhieuNhanPhong { MaPhieuNhan = Ma("CIE"), MaKhach = maKhach, NgayNhan = Luc(goc - 7, 15) };
            nhanE.ChiTietPhieuNhans.Add(new ChiTietPhieuNhan { MaPhieuNhan = nhanE.MaPhieuNhan, MaPhong = r2, NgayNhan = Ngay(goc - 7), NgayTra = Ngay(goc - 5), SoNguoi = 1, DonGia = 500_000m, TrangThai = TrangThaiChiTietPhieuNhan.DA_TRA_PHONG });
            var hdE = new HoaDon
            {
                MaHD = Ma("HDE"), MaPhieuNhan = nhanE.MaPhieuNhan, MaNV = "NV02", NgayLap = Luc(goc - 5, 11), TienPhong = 1_000_000m, TienDV = 0, PhuThu = 0, TienDaCoc = 0,
                TongTien = 1_000_000m, HinhThucThanhToan = HinhThucThanhToan.TIEN_MAT, TrangThaiThanhToan = TrangThaiThanhToan.THANH_TOAN_MOT_PHAN
            };
            hdE.ChiTietHoaDons.Add(new ChiTietHoaDon { MaHD = hdE.MaHD, LoaiKhoanMuc = LoaiKhoanMuc.TIEN_PHONG, MoTa = "Tiền phòng E x2 đêm", SoLuong = 2, DonGia = 500_000m, ThanhTien = 1_000_000m });
            hdE.ChiTietThanhToans.Add(new ChiTietThanhToan { MaHD = hdE.MaHD, HinhThucThanhToan = HinhThucThanhToan.TIEN_MAT, SoTien = 300_000m, ThoiGianThanhToan = Luc(goc - 5, 11, 5), MaTaiKhoanThuNgan = "NV02" });
            nhanE.HoaDons.Add(hdE);

            db.PhieuDatPhongs.AddRange(a, c, d);
            db.PhieuNhanPhongs.AddRange(nhanA, nhanB, nhanE);
            db.LichSuTinhTrangPhongs.AddRange(ls);
            await Task.CompletedTask;
        });
        return new LichSuGiaLap(maLoai, r1, r2, r3, maKhach, Ma("HDE"), hauTo);
    }


    [Fact]
    public async Task Overview_KpiOccupancyAdrRevPar_DungDapSoTinhTay()
    {
        await DangNhapCacVaiTroAsync();
        const int g = -330;
        var (tu, den) = (Ngay(g), Ngay(g + 2));
        await DungLichSuAsync("Overview", "9401", "9402", "9403", "0398501001", g);

        var bc = await LayAsync<OverviewReportDto>($"/api/v1/reports/overview?{Q(tu, den)}", AuthQuanLy);
        var ky = bc.KyNay;
        var tongPhong = ky.TongSoPhong;
        Assert.True(tongPhong >= 15);

        Assert.Equal(3, ky.SoNgay);
        Assert.Equal(3, ky.SoDemPhongBan);
        var khaDung = await KhaDungAsync(tu, den);
        Assert.Equal(khaDung, ky.SoDemPhongKhaDung);
        Assert.Equal(1_700_000m, ky.DoanhThuPhong);
        Assert.Equal(1_770_000m, ky.DoanhThu);
        Assert.Equal(70_000m, ky.DoanhThuDichVu);
        Assert.Equal(Math.Round(3m * 100m / khaDung, 2), ky.CongSuatPhanTram);
        Assert.Equal(Math.Round(1_700_000m / 3m, 0, MidpointRounding.AwayFromZero), ky.Adr);
        Assert.Equal(Math.Round(1_700_000m / khaDung, 0, MidpointRounding.AwayFromZero), ky.RevPar);
        Assert.Equal(3, ky.SoDatPhongMoi);
        Assert.Equal(1, ky.SoHuy);
        Assert.Equal(1, ky.SoKhongDen);
        Assert.Equal(33.33m, ky.TyLeHuyPhanTram);
        Assert.Equal(33.33m, ky.TyLeKhongDenPhanTram);
        Assert.Equal(2, ky.SoCheckIn);
        Assert.Equal(2, ky.SoCheckOut);

        Assert.Equal(Ngay(g - 3), bc.KyTruoc.TuNgay);
        Assert.Equal(Ngay(g - 1), bc.KyTruoc.DenNgay);
        Assert.Equal(0, bc.KyTruoc.SoDemPhongBan);
        Assert.Null(bc.ThayDoi.DoanhThu);
        Assert.Null(bc.ThayDoi.RevPar);

        Assert.Equal("NGAY", bc.NhomTheo);
        Assert.Equal(3, bc.ChuoiKyNay.Count);
        Assert.Equal(new[] { 600_000m, 1_100_000m, 0m }, bc.ChuoiKyNay.Select(x => x.DoanhThuPhong).ToArray());
        Assert.Equal(new[] { 0m, 0m, 1_770_000m }, bc.ChuoiKyNay.Select(x => x.DoanhThu).ToArray());
        Assert.Equal(new[] { Math.Round(100m / await PhongTrongNgayAsync(tu), 2), Math.Round(200m / await PhongTrongNgayAsync(tu.AddDays(1)), 2), 0m }, bc.ChuoiKyNay.Select(x => x.CongSuatPhanTram).ToArray());
        Assert.Equal(new[] { 3, 0, 0 }, bc.ChuoiKyNay.Select(x => x.SoDatPhongMoi).ToArray());
        Assert.Equal(1_100_000m / 2m, bc.ChuoiKyNay[1].Adr);
        Assert.Equal(ky.DoanhThuPhong, bc.ChuoiKyNay.Sum(x => x.DoanhThuPhong));
        Assert.Equal(ky.DoanhThu, bc.ChuoiKyNay.Sum(x => x.DoanhThu));
    }

    [Fact]
    public async Task Overview_SoSanhKyTruoc_TheoNgayTheoThangVaKiemTraDauVao()
    {
        await DangNhapCacVaiTroAsync();
        const int g = -270;
        var (tu, den) = (Ngay(g), Ngay(g + 2));
        await DungLichSuAsync("So sánh", "9404", "9405", "9406", "0398501002", g);

        var trong = await LayAsync<OverviewReportDto>($"/api/v1/reports/overview?{Q(Ngay(g + 3), Ngay(g + 5))}", AuthQuanLy);
        Assert.Equal(tu, trong.KyTruoc.TuNgay);
        Assert.Equal(den, trong.KyTruoc.DenNgay);
        Assert.Equal(0, trong.KyNay.DoanhThu);
        Assert.Equal(1_770_000m, trong.KyTruoc.DoanhThu);
        Assert.Equal(-100m, trong.ThayDoi.DoanhThu);
        Assert.Equal(-100m, trong.ThayDoi.DoanhThuPhong);
        Assert.Equal(-100m, trong.ThayDoi.CongSuat);
        Assert.Equal(-100m, trong.ThayDoi.SoDatPhongMoi);
        Assert.Equal(3, trong.ChuoiKyTruoc.Count);

        Assert.Null((await LayAsync<OverviewReportDto>($"/api/v1/reports/overview?{Q(tu, den)}", AuthQuanLy)).ThayDoi.DoanhThuPhong);

        var thang = await LayAsync<OverviewReportDto>($"/api/v1/reports/overview?{Q(Ngay(g - 4), Ngay(g + 95))}", AuthQuanLy);
        Assert.Equal("THANG", thang.NhomTheo);
        Assert.InRange(thang.ChuoiKyNay.Count, 4, 5);
        Assert.Equal(1_770_000m, thang.ChuoiKyNay.Sum(x => x.DoanhThu));
        Assert.Equal(1_700_000m, thang.ChuoiKyNay.Sum(x => x.DoanhThuPhong));
        Assert.All(thang.ChuoiKyNay, x => Assert.Matches(@"^\d\d/\d{4}$", x.Nhan));
        var ngay = await LayAsync<OverviewReportDto>($"/api/v1/reports/overview?{Q(Ngay(g - 4), Ngay(g + 95))}&nhomTheo=NGAY", AuthQuanLy);
        Assert.Equal(100, ngay.ChuoiKyNay.Count);

        await DocLoiAsync(await GuiAsync(HttpMethod.Get, $"/api/v1/reports/overview?{Q(tu, den)}&nhomTheo=TUAN", AuthQuanLy), HttpStatusCode.BadRequest, "NHOM_THEO_KHONG_HOP_LE");
        await DocLoiAsync(await GuiAsync(HttpMethod.Get, $"/api/v1/reports/overview?{Q(den, tu)}", AuthQuanLy), HttpStatusCode.BadRequest, "KHOANG_NGAY_KHONG_HOP_LE");
        await DocLoiAsync(await GuiAsync(HttpMethod.Get, $"/api/v1/reports/overview?{Q(Ngay(-400), HomNay)}", AuthQuanLy), HttpStatusCode.BadRequest, "KHOANG_NGAY_QUA_DAI");
    }

    [Fact]
    public async Task DoanhThuChiTiet_TheoNgayThangLoaiPhongNguonDichVuVaHinhThucThanhToan()
    {
        await DangNhapCacVaiTroAsync();
        const int g = -318;
        var (tu, den) = (Ngay(g), Ngay(g + 2));
        var d = await DungLichSuAsync("Doanh thu", "9407", "9408", "9409", "0398501003", g);

        var bc = await LayAsync<RevenueBreakdownDto>($"/api/v1/reports/revenue-breakdown?{Q(tu, den)}", AuthQuanLy);
        Assert.Equal(1_770_000m, bc.TongDoanhThu);
        Assert.Equal(new[] { 0m, 0m, 1_770_000m }, bc.TheoNgay.Select(x => x.DoanhThu).ToArray());
        Assert.Equal(bc.TongDoanhThu, bc.TheoThang.Sum(x => x.DoanhThu));
        Assert.All(bc.TheoThang, x => Assert.Matches(@"^\d{4}-\d\d$", x.Ma));

        var cu = await LayAsync<RevenueReportDto>($"/api/v1/reports/revenue?{Q(tu, den)}", AuthQuanLy);
        Assert.Equal(cu.TongCong, bc.TongDoanhThu);
        Assert.Equal(cu.TheoNgay.Select(x => x.DoanhThu), bc.TheoNgay.Select(x => x.DoanhThu));

        var loai = Assert.Single(bc.TheoLoaiPhong);
        Assert.Equal(d.MaLoai, loai.Ma);
        Assert.Equal(1_700_000m, loai.DoanhThu);
        Assert.Equal(3, loai.SoLuong);
        Assert.Equal(100m, loai.TyTrongPhanTram);
        Assert.Equal(1_700_000m, bc.TheoNguonDat.Sum(x => x.DoanhThu));
        var web = bc.TheoNguonDat.Single(x => x.Ma == "WEBSITE");
        var vangLai = bc.TheoNguonDat.Single(x => x.Ma == "VANG_LAI");
        Assert.Equal((1_200_000m, 2), (web.DoanhThu, web.SoLuong));
        Assert.Equal((500_000m, 1), (vangLai.DoanhThu, vangLai.SoLuong));
        Assert.DoesNotContain(bc.TheoNguonDat, x => x.Ma == "QUAY_LE_TAN");
        Assert.Equal(70.59m, web.TyTrongPhanTram);

        var dichVu = Assert.Single(bc.TheoDichVu);
        Assert.Equal(("DV01", "Giặt ủi", 70_000m, 2), (dichVu.Ma, dichVu.Ten, dichVu.DoanhThu, dichVu.SoLuong));

        var tienMat = bc.TheoHinhThucThanhToan.Single(x => x.Ma == "TIEN_MAT");
        var chuyenKhoan = bc.TheoHinhThucThanhToan.Single(x => x.Ma == "CHUYEN_KHOAN");
        Assert.Equal((1_070_000m, 2), (tienMat.DoanhThu, tienMat.SoLuong));
        Assert.Equal((200_000m, 1), (chuyenKhoan.DoanhThu, chuyenKhoan.SoLuong));
        Assert.Equal(84.25m, tienMat.TyTrongPhanTram);
        Assert.Equal(1_270_000m, bc.TheoHinhThucThanhToan.Sum(x => x.DoanhThu));

        await DocLoiAsync(await GuiAsync(HttpMethod.Get, $"/api/v1/reports/revenue-breakdown?{Q(den, tu)}", AuthQuanLy), HttpStatusCode.BadRequest, "KHOANG_NGAY_KHONG_HOP_LE");
    }

    [Fact]
    public async Task BaoCaoDatPhong_TrenDuLieuDungSan_TheoTrangThaiNguonLoaiVaCoc()
    {
        await DangNhapCacVaiTroAsync();
        const int g = -294;
        var (tu, den) = (Ngay(g), Ngay(g + 2));
        await DungLichSuAsync("Đặt phòng", "9414", "9415", "9416", "0398501005", g);
        var bc = await LayAsync<BookingReportDto>($"/api/v1/reports/bookings?{Q(tu, den)}", AuthQuanLy);

        Assert.Equal(3, bc.TongSoPhieu);
        Assert.Equal(1, bc.TheoTrangThai.Single(x => x.Ma == "DA_NHAN_PHONG").SoLuong);
        Assert.Equal(1, bc.TheoTrangThai.Single(x => x.Ma == "DA_HUY").SoLuong);
        Assert.Equal(1, bc.TheoTrangThai.Single(x => x.Ma == "KHONG_DEN").SoLuong);
        Assert.Equal(0, bc.TheoTrangThai.Single(x => x.Ma == "CHO_XAC_NHAN").SoLuong);
        Assert.Equal(2, bc.TheoNguon.Single(x => x.Ma == "WEBSITE").SoLuong);
        Assert.Equal(1, bc.TheoNguon.Single(x => x.Ma == "QUAY_LE_TAN").SoLuong);
        Assert.Equal(1_200_000m + 600_000m, bc.TheoNguon.Single(x => x.Ma == "WEBSITE").GiaTri);
        Assert.Equal(1, bc.SoPhieuDoan);
        Assert.Equal(1, bc.SoPhongDoan);
        Assert.Equal(33.33m, bc.TyLeHuyPhanTram);
        Assert.Equal(33.33m, bc.TyLeKhongDenPhanTram);
        Assert.Equal(300_000m, bc.TongCocHoan);
        Assert.Equal(200_000m, bc.TongCocGiuLai);
        Assert.Equal(2, bc.HuyGanDay.Count);
        var huy = bc.HuyGanDay.Single(x => x.TrangThai == "DA_HUY");
        Assert.Equal(("Khách đổi lịch", 300_000m), (huy.LyDoHuy, huy.SoTienHoanCoc));
        Assert.Contains("NV02", huy.HuyBoi);
        Assert.Equal(200_000m, bc.HuyGanDay.Single(x => x.TrangThai == "KHONG_DEN").TienCoc);
    }



}
