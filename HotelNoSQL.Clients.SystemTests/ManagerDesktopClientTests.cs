using System.Net;
using HotelNoSQL.Desktop.Services;
using HotelNoSQL.Desktop.ViewModels;

namespace HotelNoSQL.Clients.SystemTests;

[Collection(ClientSystemCollection.Name)]
public class ManagerDesktopClientTests
{
    private const string MatKhauSeed = "Demo@123";

    private readonly ClientSystemFixture _f;

    public ManagerDesktopClientTests(ClientSystemFixture fixture) => _f = fixture;

    private static DateOnly HomNay => DateOnly.FromDateTime(DateTime.Now);

    private static async Task ChoAsync(Func<bool> dieuKien, string moTa)
    {
        for (var i = 0; i < 120 && !dieuKien(); i++)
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

    private async Task<string> TaoHoaDonConNoAsync(ApiClient quanLy, ApiClient leTan, string tenLoai, string soPhong, string sdt, string cccd)
    {
        var loai = await quanLy.CreateRoomTypeAsync(new YeuCauLoaiPhong(tenLoai, 2, 500_000m, 100_000m));
        var phong = await quanLy.CreateRoomAsync(new YeuCauPhong(soPhong, 6, loai.MaLoai, null));
        var khach = await leTan.TaoKhachHangAsync(new YeuCauKhachHang("Khách " + tenLoai, sdt, cccd, null, null));
        var nhan = await leTan.NhanKhachVangLaiAsync(new YeuCauNhanPhongVangLai(khach.MaKhach, new List<ThongTinNhanPhong> { new(phong.MaPhong, cccd, 1) }, DateOnly.FromDateTime(DateTime.Today.AddDays(1))));
        var tra = await leTan.TraPhongAsync(nhan.MaPhieuNhan, phong.MaPhong, false);
        Assert.False(string.IsNullOrEmpty(tra.MaHoaDon));
        return tra.MaHoaDon;
    }



    [Fact]
    public async Task D2_SoDoPhong_GomTheoTang_DuPhong_KemLichSuKhiChonPhong()
    {
        try
        {
            var quanLy = await DangNhapAsync("quanly");
            var loai = await quanLy.CreateRoomTypeAsync(new YeuCauLoaiPhong("AUDIT D2", 2, 400_000m, 50_000m));
            var phong = await quanLy.CreateRoomAsync(new YeuCauPhong("6601", 9, loai.MaLoai, null));
            await quanLy.CapNhatTinhTrangPhongAsync(phong.MaPhong, "VD", "Audit D2 - dọn phòng");

            var mh = new DashboardViewModel(quanLy);
            await ChoAsync(() => mh.DanhSachPhong.Any(x => x.MaPhong == phong.MaPhong), "tải sơ đồ phòng");

            Assert.Equal(mh.DanhSachPhong.Count, mh.PhongTheoTang.Sum(x => x.Phongs.Count));
            Assert.Equal(mh.DanhSachPhong.Select(x => x.Tang).Distinct().Count(), mh.PhongTheoTang.Count);
            Assert.Equal(mh.PhongTheoTang.Select(x => x.Tang).OrderBy(x => x), mh.PhongTheoTang.Select(x => x.Tang));
            var tang9 = mh.PhongTheoTang.Single(x => x.Tang == 9);
            Assert.Contains(tang9.Phongs, x => x.MaPhong == phong.MaPhong);
            Assert.Contains("Tầng 9", tang9.TieuDe);

            Assert.True(mh.CoTheDoiTrangThai);
            mh.ChonPhongCommand.Execute(mh.DanhSachPhong.Single(x => x.MaPhong == phong.MaPhong));

            mh.TrangThaiMoi = "OOO";
            Assert.True(mh.CanLyDo);
            mh.GhiChu = "";
            await mh.CapNhatTrangThaiCommand.ExecuteAsync(null);
            Assert.Contains("lý do", mh.ThongBao);
            Assert.Equal("VD", (await quanLy.GetRoomsAsync()).Single(x => x.MaPhong == phong.MaPhong).TinhTrang);

            mh.GhiChu = "Audit D2 - điều hòa hỏng";
            await mh.CapNhatTrangThaiCommand.ExecuteAsync(null);
            Assert.Equal("OOO", (await quanLy.GetRoomsAsync()).Single(x => x.MaPhong == phong.MaPhong).TinhTrang);
        }
        finally
        {
            AppSession.Current.Clear();
        }
    }





    [Fact]
    public async Task D19_QuanLyXemPhieuTheoNguonVaLoai_HuyPhaiCoLyDo_HienThongTinHuyVaLichSu()
    {
        try
        {
            var quanLy = await DangNhapAsync("quanly");
            var leTan = await DangNhapAsync("letan");
            var loai = await quanLy.CreateRoomTypeAsync(new YeuCauLoaiPhong("AUDIT D19Q", 2, 500_000m, 100_000m));
            await quanLy.CreateRoomAsync(new YeuCauPhong("6603", 6, loai.MaLoai, null));
            var khach = await leTan.TaoKhachHangAsync(new YeuCauKhachHang("Khách Audit D19Q", "0395660103", "079266010301", null, null));
            var phieu = await leTan.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", khach.MaKhach, HomNay.AddDays(50), HomNay.AddDays(51),
                new List<DongYeuCauDatPhong> { new(loai.MaLoai, 1) }, null));

            var quanLyLai = await DangNhapAsync("quanly");
            var mh = new QuanLyDatPhongViewModel(quanLyLai, coTheThaoTac: false, coTheDuyet: true) { TuKhoa = "0395660103" };
            await mh.TaiCommand.ExecuteAsync(null);
            var dong = Assert.Single(mh.DanhSach);
            Assert.Equal("Quầy lễ tân", dong.NguonHienThi);
            Assert.Equal("Cá nhân", dong.LoaiHienThi);

            mh.LocNguon = "WEBSITE";
            await mh.TaiCommand.ExecuteAsync(null);
            Assert.Empty(mh.DanhSach);
            mh.LocNguon = "QUAY_LE_TAN";
            mh.LocLoai = "DOAN";
            await mh.TaiCommand.ExecuteAsync(null);
            Assert.Empty(mh.DanhSach);
            mh.LocLoai = "";
            await mh.TaiCommand.ExecuteAsync(null);
            Assert.Single(mh.DanhSach);

            mh.PhieuDaChon = mh.DanhSach.Single();
            Assert.False(mh.CheDoChiXem);
            Assert.False(mh.CoTheXacNhanCoc);
            Assert.True(mh.CoTheHuy);
            Assert.True(mh.LyDoBatBuoc);
            Assert.False(mh.CoTheKhongDen);
            await mh.HuyPhieuCommand.ExecuteAsync(null);
            Assert.Contains("lý do", mh.ThongBao);
            Assert.Equal("CHO_XAC_NHAN", (await quanLyLai.TimKiemPhieuDatAsync("0395660103")).Single().TrangThai);

            await quanLyLai.HuyDatPhongAsync(phieu.MaPhieuDat, new YeuCauHuyDatPhong("Audit D19Q - khách đổi kế hoạch"));
            await mh.TaiCommand.ExecuteAsync(null);
            mh.PhieuDaChon = mh.DanhSach.Single();
            Assert.True(mh.DaHuyHoacKhongDen);
            Assert.Contains("Audit D19Q - khách đổi kế hoạch", mh.ThongTinHuy);
            Assert.Contains("Nguyễn Văn Quản", mh.ThongTinHuy);
            Assert.False(mh.CoTheHuy);
        }
        finally
        {
            AppSession.Current.Clear();
        }
    }


    [Fact]
    public async Task D15_PhanQuyen_ThemVaSuaNhanVien_TrangThaiDangNhap()
    {
        try
        {
            var quanLy = await DangNhapAsync("quanly");
            var mh = new PhanQuyenViewModel(quanLy);
            await ChoAsync(() => mh.NhanVien.Count > 0 && mh.VaiTro.Count > 0, "tải vai trò và nhân viên");
            Assert.DoesNotContain(mh.VaiTro, x => x.TenVaiTro == "KHACH_HANG");
            Assert.DoesNotContain(mh.VaiTroChoNhanVien, x => x.TenVaiTro == "KHACH_HANG");

            mh.MoThemNhanVienCommand.Execute(null);
            Assert.True(mh.DangSuaNhanVien);
            Assert.True(mh.LaTaoMoi);
            Assert.Equal("Thêm nhân viên", mh.TieuDeNhanVien);
            mh.NvHoTen = "Nhân viên Audit D15";
            mh.NvSoDT = "0395660104";
            mh.NvChucVu = "Lễ tân ca tối";
            mh.NvTenDangNhap = "nv_audit_d15";
            mh.NvMatKhau = "123";
            await mh.LuuNhanVienCommand.ExecuteAsync(null);
            Assert.True(mh.DangSuaNhanVien);
            Assert.False(string.IsNullOrEmpty(mh.ThongBao));

            mh.NvMatKhau = "MatKhauTam@2026";
            await mh.LuuNhanVienCommand.ExecuteAsync(null);
            Assert.False(mh.DangSuaNhanVien, mh.ThongBao);
            var moi = Assert.Single(mh.NhanVien, x => x.TenDangNhap == "nv_audit_d15");
            Assert.Equal("Đang hoạt động", moi.TrangThaiHienThi);
            Assert.Equal("Chưa đăng nhập", moi.DangNhapCuoiHienThi);

            var nv = new ApiClient(_f.ApiFactory.CreateClient());
            var kq = await nv.LoginAsync("nv_audit_d15", "MatKhauTam@2026");
            Assert.False(string.IsNullOrEmpty(kq.AccessToken));
            await mh.TaiCommand.ExecuteAsync(null);
            Assert.NotEqual("Chưa đăng nhập", mh.NhanVien.Single(x => x.TenDangNhap == "nv_audit_d15").DangNhapCuoiHienThi);

            mh.NhanVienDaChon = mh.NhanVien.Single(x => x.TenDangNhap == "nv_audit_d15");
            mh.MoSuaNhanVienCommand.Execute(null);
            Assert.False(mh.LaTaoMoi);
            Assert.Equal("Sửa thông tin nhân viên", mh.TieuDeNhanVien);
            Assert.Equal("Nhân viên Audit D15", mh.NvHoTen);
            mh.NvChucVu = "Lễ tân trưởng ca";
            await mh.LuuNhanVienCommand.ExecuteAsync(null);
            Assert.Equal("Lễ tân trưởng ca", mh.NhanVien.Single(x => x.TenDangNhap == "nv_audit_d15").ChucVu);

            mh.NhanVienDaChon = null;
            mh.MoSuaNhanVienCommand.Execute(null);
            Assert.Contains("chọn một nhân viên", mh.ThongBao);
        }
        finally
        {
            AppSession.Current.Clear();
        }
    }


}
