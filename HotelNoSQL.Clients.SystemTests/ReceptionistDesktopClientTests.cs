using System.Net;
using HotelNoSQL.Desktop.Services;
using HotelNoSQL.Desktop.ViewModels;

namespace HotelNoSQL.Clients.SystemTests;

[Collection(ClientSystemCollection.Name)]
public class ReceptionistDesktopClientTests
{
    private const string MatKhauSeed = "Demo@123";

    private readonly ClientSystemFixture _f;

    public ReceptionistDesktopClientTests(ClientSystemFixture fixture) => _f = fixture;

    private static DateOnly HomNay => DateOnly.FromDateTime(DateTime.Now);

    private static async Task ChoAsync(Func<bool> dieuKien, string moTa)
    {
        for (var i = 0; i < 160 && !dieuKien(); i++)
            await Task.Delay(50);
        Assert.True(dieuKien(), $"Quá thời gian chờ: {moTa}");
    }

    private async Task<ApiClient> DangNhapAsync(string tenDangNhap)
    {
        var api = new ApiClient(_f.ApiFactory.CreateClient());
        var ketQua = await api.LoginAsync(tenDangNhap, MatKhauSeed);
        api.SetAccessToken(ketQua.AccessToken);
        AppSession.Current.Start(ketQua.AccessToken, ketQua.RefreshToken);
        AppSession.Current.DatQuyen((await api.GetQuyenCuaToiAsync()).Quyen);
        return api;
    }

    private async Task<(LoaiPhongDto Loai, List<PhongDto> Phongs)> TaoLoaiVaPhongAsync(ApiClient quanLy, string tenLoai, decimal donGia, params string[] tenPhongs)
    {
        var loai = await quanLy.CreateRoomTypeAsync(new YeuCauLoaiPhong(tenLoai, 2, donGia, 100_000m));
        var phongs = new List<PhongDto>();
        foreach (var ten in tenPhongs) phongs.Add(await quanLy.CreateRoomAsync(new YeuCauPhong(ten, 6, loai.MaLoai, null)));
        return (loai, phongs);
    }



    [Fact]
    public async Task D4_NhanPhongSom_CanLyDo_VaNgayDonDoiVeHomNay()
    {
        try
        {
            var quanLy = await DangNhapAsync("quanly");
            var (loai, phongs) = await TaoLoaiVaPhongAsync(quanLy, "LTD Nhận sớm", 500_000m, "6721", "6722");
            var leTan = await DangNhapAsync("letan");
            var khach = await leTan.TaoKhachHangAsync(new YeuCauKhachHang("Khách LTD Sớm", "0395670003", "079267000301", null, null));
            var phieu = await leTan.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", khach.MaKhach, HomNay.AddDays(1), HomNay.AddDays(3), [new(loai.MaLoai, 1)], null));
            await leTan.XacNhanDatCocAsync(phieu.MaPhieuDat);

            var mh = new NhanPhongViewModel(leTan) { TuKhoa = "0395670003" };
            await mh.TimPhieuDatCommand.ExecuteAsync(null);
            mh.PhieuDatDaChon = Assert.Single(mh.DanhSachPhieuDat);
            await ChoAsync(() => mh.LaNhanSom, "tải thông tin nhận sớm của phiếu");
            await ChoAsync(() => mh.PhongCuaPhieuDat.Count == 1, "tải phòng của phiếu");

            await mh.NhanTheoPhieuCommand.ExecuteAsync(null);
            Assert.Contains("lý do nhận phòng sớm", mh.ThongBao);
            Assert.Equal(HomNay.AddDays(1), (await leTan.GetChiTietPhieuDatAsync(phieu.MaPhieuDat)).NgayDonDuKien);

            mh.LyDoNhanSom = "Khách đáp chuyến bay sớm";
            await mh.NhanTheoPhieuCommand.ExecuteAsync(null);
            Assert.Contains("Đã nhận phòng", mh.ThongBao);
            Assert.Contains("dời về hôm nay", mh.ThongBao);
            var sau = await leTan.GetChiTietPhieuDatAsync(phieu.MaPhieuDat);
            Assert.Equal(HomNay, sau.NgayDonDuKien);
            Assert.Equal("DA_NHAN_PHONG", sau.TrangThai);

            var phieuHomNay = await leTan.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", khach.MaKhach, HomNay, HomNay.AddDays(1), [new(loai.MaLoai, 1)], null));
            mh.PhieuDatDaChon = new PhieuDatTomTatDto { MaPhieuDat = phieuHomNay.MaPhieuDat, NgayDonDuKien = HomNay, NgayTraDuKien = HomNay.AddDays(1) };
            Assert.False(mh.LaNhanSom);
            Assert.NotNull(phongs);
        }
        finally
        {
            AppSession.Current.Clear();
        }
    }


    [Fact]
    public async Task D5_GiaHan_KiemTraNgayVaGiaHanThatSu()
    {
        try
        {
            var quanLy = await DangNhapAsync("quanly");
            var (_, phongs) = await TaoLoaiVaPhongAsync(quanLy, "LTD Gia hạn", 500_000m, "6731");
            var leTan = await DangNhapAsync("letan");
            var khach = await leTan.TaoKhachHangAsync(new YeuCauKhachHang("Khách LTD Gia hạn", "0395670004", "079267000401", null, null));
            var nhan = await leTan.NhanKhachVangLaiAsync(new YeuCauNhanPhongVangLai(khach.MaKhach, [new(phongs[0].MaPhong, null, 2)], HomNay.AddDays(1)));

            var mh = new DoiPhongViewModel(leTan);
            await ChoAsync(() => mh.LuotDangO.Any(x => x.MaPhieuNhan == nhan.MaPhieuNhan), "tải lượt đang ở");
            mh.LuotDaChon = mh.LuotDangO.Single(x => x.MaPhieuNhan == nhan.MaPhieuNhan);
            Assert.Equal(HomNay.AddDays(1), mh.LuotDaChon.NgayTraDuKien);

            await mh.GiaHanCommand.ExecuteAsync(null);
            Assert.Contains("Chọn ngày trả mới", mh.ThongBao);
            mh.NgayGiaHan = DateTime.Today;
            await mh.GiaHanCommand.ExecuteAsync(null);
            Assert.Contains("sau hôm nay", mh.ThongBao);
            mh.NgayGiaHan = DateTime.Today.AddDays(1);
            await mh.GiaHanCommand.ExecuteAsync(null);
            Assert.Contains("sau ngày trả dự kiến hiện tại", mh.ThongBao);

            mh.NgayGiaHan = DateTime.Today.AddDays(4);
            mh.LyDoGiaHan = "Khách xin ở thêm";
            await mh.GiaHanCommand.ExecuteAsync(null);
            Assert.Contains("thêm 3 đêm", mh.ThongBao);
            Assert.Contains("1.500.000", mh.ThongBao.Replace(",", "."));
            await ChoAsync(() => mh.LuotDangO.Any(x => x.MaPhieuNhan == nhan.MaPhieuNhan && x.NgayTraDuKien == HomNay.AddDays(4)), "làm mới danh sách sau gia hạn");
            Assert.Null(mh.NgayGiaHan);

            var (_, phongsRe) = await TaoLoaiVaPhongAsync(quanLy, "LTD Rẻ", 200_000m, "6732");
            var loi = await Assert.ThrowsAsync<LoiYeuCauApi>(() => leTan.DoiPhongAsync(nhan.MaPhieuNhan, phongs[0].MaPhong, new YeuCauDoiPhong(phongsRe[0].MaPhong, null)));
            Assert.Equal(HttpStatusCode.BadRequest, loi.StatusCode);
            var kq = await leTan.DoiPhongAsync(nhan.MaPhieuNhan, phongs[0].MaPhong, new YeuCauDoiPhong(phongsRe[0].MaPhong, "Khách đổi sang phòng rẻ hơn"));
            Assert.Equal("HA_HANG", kq.LoaiDoi);
            Assert.Equal("hạ hạng", kq.LoaiDoiHienThi);
            Assert.Equal(HomNay.AddDays(4), (await leTan.GetLuotDangOAsync()).Single(x => x.MaPhieuNhan == nhan.MaPhieuNhan).NgayTraDuKien);
        }
        finally
        {
            AppSession.Current.Clear();
        }
    }




    [Fact]
    public async Task D6_HuyDongDichVu_ChiKhiCoLyDo_ApiThat()
    {
        try
        {
            var quanLy = await DangNhapAsync("quanly");
            var (_, phongs) = await TaoLoaiVaPhongAsync(quanLy, "LTD Dịch vụ", 500_000m, "6761");
            var dv = await quanLy.CreateServiceAsync(new YeuCauDichVu("LTD Giặt ủi", 40_000m, "kg"));
            var leTan = await DangNhapAsync("letan");
            var khach = await leTan.TaoKhachHangAsync(new YeuCauKhachHang("Khách LTD Dịch vụ", "0395670006", "079267000601", null, null));
            var nhan = await leTan.NhanKhachVangLaiAsync(new YeuCauNhanPhongVangLai(khach.MaKhach, [new(phongs[0].MaPhong, null, 1)], DateOnly.FromDateTime(DateTime.Today.AddDays(1))));

            var mh = new DichVuSuDungViewModel(leTan);
            await ChoAsync(() => mh.Luot.Any(x => x.MaPhieuNhan == nhan.MaPhieuNhan) && mh.DichVu.Any(x => x.MaDV == dv.MaDV), "tải lượt ở và dịch vụ");
            mh.LuotDaChon = mh.Luot.Single(x => x.MaPhieuNhan == nhan.MaPhieuNhan);
            mh.DichVuDaChon = mh.DichVu.Single(x => x.MaDV == dv.MaDV);
            mh.SoLuong = 5;
            await mh.ThemCommand.ExecuteAsync(null);
            await ChoAsync(() => mh.DaDung.Count == 1, "hiện dịch vụ đã dùng");
            Assert.Equal(200_000m, mh.TongCong);
            Assert.True(mh.DaDung.Single().MaChiTietDV > 0);

            await mh.HuyDongCommand.ExecuteAsync(null);
            Assert.Contains("Chọn dòng dịch vụ", mh.ThongBao);
            mh.DongDaChon = mh.DaDung.Single();
            await mh.HuyDongCommand.ExecuteAsync(null);
            Assert.Contains("lý do", mh.ThongBao);
            Assert.Single(await leTan.GetDichVuSuDungAsync(nhan.MaPhieuNhan, phongs[0].MaPhong));

            var loi = await Assert.ThrowsAsync<LoiYeuCauApi>(() => leTan.HuyDongDichVuAsync(nhan.MaPhieuNhan, phongs[0].MaPhong, mh.DongDaChon.MaChiTietDV, " "));
            Assert.Equal(HttpStatusCode.BadRequest, loi.StatusCode);
            await leTan.HuyDongDichVuAsync(nhan.MaPhieuNhan, phongs[0].MaPhong, mh.DongDaChon.MaChiTietDV, "Ghi nhầm số lượng");
            Assert.Empty(await leTan.GetDichVuSuDungAsync(nhan.MaPhieuNhan, phongs[0].MaPhong));

            await leTan.ThemDichVuAsync(nhan.MaPhieuNhan, phongs[0].MaPhong, new YeuCauDichVuSuDung(dv.MaDV, 1));
            var dong = (await leTan.GetDichVuSuDungAsync(nhan.MaPhieuNhan, phongs[0].MaPhong)).Single();
            await leTan.TraPhongAsync(nhan.MaPhieuNhan, phongs[0].MaPhong, false);
            var loi2 = await Assert.ThrowsAsync<LoiYeuCauApi>(() => leTan.HuyDongDichVuAsync(nhan.MaPhieuNhan, phongs[0].MaPhong, dong.MaChiTietDV, "x"));
            Assert.Equal(HttpStatusCode.Conflict, loi2.StatusCode);
        }
        finally
        {
            AppSession.Current.Clear();
        }
    }


    [Fact]
    public async Task D9_KhachHang_DanhSachCheCccd_ChiTietDayDu_LichSuGomLuotVangLai()
    {
        try
        {
            var quanLy = await DangNhapAsync("quanly");
            var (_, phongs) = await TaoLoaiVaPhongAsync(quanLy, "LTD Khách", 500_000m, "6771");
            var leTan = await DangNhapAsync("letan");
            var khach = await leTan.TaoKhachHangAsync(new YeuCauKhachHang("Khách LTD Nhạy cảm", "0395670007", "079267000701", null, null));
            var nhan = await leTan.NhanKhachVangLaiAsync(new YeuCauNhanPhongVangLai(khach.MaKhach, [new(phongs[0].MaPhong, null, 1)], DateOnly.FromDateTime(DateTime.Today.AddDays(1))));

            var ds = await leTan.TimKiemKhachHangAsync("0395670007");
            Assert.Equal("********0701", Assert.Single(ds).CCCD);
            var chiTiet = await leTan.GetChiTietKhachHangAsync(khach.MaKhach);
            Assert.Equal("079267000701", chiTiet.CCCD);
            var luot = Assert.Single(chiTiet.LichSuLuuTru);
            Assert.Null(luot.MaPhieuDat);
            Assert.Equal(nhan.MaPhieuNhan, luot.MaPhieuNhan);
            Assert.Equal("VANG_LAI", luot.LoaiLuuTru);
            Assert.Contains("vãng lai", luot.MaHienThi);
            Assert.Contains(phongs[0].MaPhong, luot.MaHienThi);
            Assert.Equal("Đang ở", luot.TrangThaiHienThi);

            var mh = new QuanLyKhachHangViewModel(leTan) { TuKhoa = "0395670007" };
            await mh.TimKiemCommand.ExecuteAsync(null);
            mh.KhachHangDaChon = Assert.Single(mh.DanhSachKhachHang);
            await ChoAsync(() => mh.Cccd == "079267000701", "nạp CCCD đầy đủ từ hồ sơ chi tiết");
            await ChoAsync(() => mh.LichSuLuuTru.Count == 1, "nạp lịch sử lưu trú");
        }
        finally
        {
            AppSession.Current.Clear();
        }
    }


    [Fact]
    public async Task D3_DatPhongTaiQuay_KhaiSoKhach_LuuVaoPhieu_VuotSucChuaBiChan()
    {
        try
        {
            var quanLy = await DangNhapAsync("quanly");
            var (loai, _) = await TaoLoaiVaPhongAsync(quanLy, "LTD Số khách", 500_000m, "6781", "6782");
            var leTan = await DangNhapAsync("letan");
            var khach = await leTan.TaoKhachHangAsync(new YeuCauKhachHang("Khách LTD Số khách", "0395670008", "079267000801", null, null));
            var ngay = HomNay.AddDays(60);

            var loi = await Assert.ThrowsAsync<LoiYeuCauApi>(() => leTan.TaoPhieuDatAsync(
                new YeuCauDatPhong("CA_NHAN", khach.MaKhach, ngay, ngay.AddDays(1), [new(loai.MaLoai, 1)], null, null, 4)));
            Assert.Equal("SO_KHACH_VUOT_SUC_CHUA", loi.MaLoi);
            Assert.Equal(HttpStatusCode.BadRequest, loi.StatusCode);

            var phieu = await leTan.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", khach.MaKhach, ngay, ngay.AddDays(1), [new(loai.MaLoai, 1)], null, null, 3));
            Assert.Equal(3, (await leTan.GetChiTietPhieuDatAsync(phieu.MaPhieuDat)).SoKhach);

            var khongKhai = await leTan.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", khach.MaKhach, ngay.AddDays(5), ngay.AddDays(6), [new(loai.MaLoai, 1)], null));
            Assert.Null((await leTan.GetChiTietPhieuDatAsync(khongKhai.MaPhieuDat)).SoKhach);

            var mh = new DatPhongViewModel(leTan) { KhachDaChon = khach, NgayNhan = DateTime.Today.AddDays(70), NgayTra = DateTime.Today.AddDays(71) };
            mh.DanhSachPhongDat.Add(new DongDatPhong(loai.MaLoai, loai.TenLoai, 1));
            foreach (var sai in new[] { "abc", "0", "-2" })
            {
                mh.SoKhachNhap = sai;
                mh.ThongBao = "";
                await mh.TaoDatPhongCommand.ExecuteAsync(null);
                Assert.Contains("Số khách phải là số nguyên từ 1", mh.ThongBao);
            }
        }
        finally
        {
            AppSession.Current.Clear();
        }
    }
}
