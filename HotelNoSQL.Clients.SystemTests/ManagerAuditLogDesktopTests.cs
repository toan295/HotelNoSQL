using HotelNoSQL.Desktop.Services;
using HotelNoSQL.Desktop.ViewModels;

namespace HotelNoSQL.Clients.SystemTests;

[Collection(ClientSystemCollection.Name)]
public class ManagerAuditLogDesktopTests
{
    private const string MatKhauSeed = "Demo@123";

    private readonly ClientSystemFixture _f;

    public ManagerAuditLogDesktopTests(ClientSystemFixture fixture) => _f = fixture;

    private async Task<ApiClient> DangNhapAsync(string tenDangNhap)
    {
        var api = new ApiClient(_f.ApiFactory.CreateClient());
        var ketQua = await api.LoginAsync(tenDangNhap, MatKhauSeed);
        api.SetAccessToken(ketQua.AccessToken);
        AppSession.Current.Start(ketQua.AccessToken, ketQua.RefreshToken);
        AppSession.Current.DatQuyen((await api.GetQuyenCuaToiAsync()).Quyen);
        return api;
    }

    private static async Task ChoAsync(Func<bool> dieuKien, string moTa)
    {
        for (var i = 0; i < 120 && !dieuKien(); i++)
            await Task.Delay(50);
        Assert.True(dieuKien(), $"Quá thời gian chờ: {moTa}");
    }

    [Fact]
    public async Task D24_QuanLyMoMan_TuDongTaiTrangDau_VaThayDungThaoTacCuaLeTan()
    {
        try
        {
            var leTan = await DangNhapAsync("letan");
            var khach = await leTan.TaoKhachHangAsync(new YeuCauKhachHang("Khách Nhật Ký D24", "0395770101", "079257010101", null, null));

            var quanLy = await DangNhapAsync("quanly");
            var mh = new NhatKyViewModel(quanLy) { TuKhoa = khach.MaKhach };
            await mh.TimCommand.ExecuteAsync(null);

            var dong = Assert.Single(mh.DanhSach, x => x.HanhDong == "TAO_KHACH" && x.DoiTuongTacDong == khach.MaKhach);
            Assert.Equal("letan", dong.TaiKhoan);
            Assert.Contains("Trần Thị Tân", dong.NguoiHienThi);
            Assert.Equal("Tạo hồ sơ khách hàng", dong.MoTaHanhDong);
            Assert.Equal("Thành công", dong.KetQuaHienThi);
            Assert.False(mh.ThongBaoLaLoi);
            Assert.Contains("1 dòng", mh.TomTat);
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task D24_KhoiTao_TuTaiDuLieu_KhongCanBamNut()
    {
        try
        {
            var quanLy = await DangNhapAsync("quanly");
            var mh = new NhatKyViewModel(quanLy);
            await ChoAsync(() => mh.DanhSach.Count > 0, "tải trang đầu nhật ký");
            Assert.True(mh.TongSo >= mh.DanhSach.Count);
            Assert.True(mh.DanhSach.Count <= 50);
            Assert.Equal(1, mh.Trang);
            for (var i = 1; i < mh.DanhSach.Count; i++) Assert.True(mh.DanhSach[i - 1].ThoiGian >= mh.DanhSach[i].ThoiGian);
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task D24_BoLocTheoTaiKhoanVaKetQua_VaNutDatLai()
    {
        try
        {
            var leTan = await DangNhapAsync("letan");
            await leTan.TaoKhachHangAsync(new YeuCauKhachHang("Khách Nhật Ký D24 B", "0395770102", "079257010102", null, null));

            var quanLy = await DangNhapAsync("quanly");
            var mh = new NhatKyViewModel(quanLy) { LocTaiKhoan = "letan", LocKetQua = "THANH_CONG" };
            await mh.TimCommand.ExecuteAsync(null);
            Assert.NotEmpty(mh.DanhSach);
            Assert.All(mh.DanhSach, x => { Assert.Equal("letan", x.TaiKhoan); Assert.Equal("THANH_CONG", x.KetQua); });

            mh.LocTaiKhoan = "khong_co_tai_khoan_nay";
            await mh.TimCommand.ExecuteAsync(null);
            Assert.Empty(mh.DanhSach);
            Assert.Equal(0, mh.TongSo);
            Assert.Contains("Không có dòng nhật ký", mh.TomTat);

            await mh.DatLaiCommand.ExecuteAsync(null);
            Assert.Equal("", mh.LocTaiKhoan);
            Assert.Equal("", mh.LocKetQua);
            Assert.Equal("", mh.TuKhoa);
            Assert.NotEmpty(mh.DanhSach);
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task D24_PhanTrang_TruocSau_KhongVuotBien()
    {
        try
        {
            var quanLy = await DangNhapAsync("quanly");
            var mh = new NhatKyViewModel(quanLy);
            await mh.TimCommand.ExecuteAsync(null);
            Assert.True(mh.TongSoTrang >= 1);

            await mh.TrangTruocCommand.ExecuteAsync(null);
            Assert.Equal(1, mh.Trang);

            if (mh.TongSoTrang > 1)
            {
                var trangDau = mh.DanhSach.Select(x => x.MaNhatKy).ToList();
                await mh.TrangSauCommand.ExecuteAsync(null);
                Assert.Equal(2, mh.Trang);
                Assert.Empty(trangDau.Intersect(mh.DanhSach.Select(x => x.MaNhatKy)));
                await mh.TrangTruocCommand.ExecuteAsync(null);
                Assert.Equal(1, mh.Trang);
            }

            for (var i = 0; i < mh.TongSoTrang + 2; i++) await mh.TrangSauCommand.ExecuteAsync(null);
            Assert.Equal(mh.TongSoTrang, mh.Trang);
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task D24_KhoangNgaySai_BaoLoiTaiMay_KhongGoiApi()
    {
        try
        {
            var quanLy = await DangNhapAsync("quanly");
            var mh = new NhatKyViewModel(quanLy);
            await mh.TimCommand.ExecuteAsync(null);
            var truoc = mh.TongSo;

            mh.LocTuNgay = DateTime.Today;
            mh.LocDenNgay = DateTime.Today.AddDays(-5);
            await mh.TimCommand.ExecuteAsync(null);
            Assert.True(mh.ThongBaoLaLoi);
            Assert.Contains("Từ ngày", mh.ThongBao);
            Assert.Equal(truoc, mh.TongSo);
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task D24_LeTanGoiNhatKy_BiTuChoi403_VaQuyenKhongCoTrongPhien()
    {
        try
        {
            var leTan = await DangNhapAsync("letan");
            Assert.False(AppSession.Current.CoQuyen(QuyenHeThong.XemNhatKy));
            var ex = await Assert.ThrowsAsync<LoiYeuCauApi>(() => leTan.GetNhatKyAsync(null, null, null, null, null, 1));
            Assert.Equal(System.Net.HttpStatusCode.Forbidden, ex.StatusCode);

            var mh = new NhatKyViewModel(leTan);
            await mh.TimCommand.ExecuteAsync(null);
            Assert.True(mh.ThongBaoLaLoi);
            Assert.Empty(mh.DanhSach);

            var quanLy = await DangNhapAsync("quanly");
            Assert.True(AppSession.Current.CoQuyen(QuyenHeThong.XemNhatKy));
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task D24_ThanhBen_ChiQuanLyThayMucNhatKy()
    {
        try
        {
            var leTan = await DangNhapAsync("letan");
            var shellLeTan = new ManHinhChinhViewModel(leTan, AppSession.Current);
            Assert.False(shellLeTan.CoQuyenNhatKy);

            var quanLy = await DangNhapAsync("quanly");
            var shellQuanLy = new ManHinhChinhViewModel(quanLy, AppSession.Current);
            Assert.True(shellQuanLy.CoQuyenNhatKy);
            Assert.True(shellQuanLy.CoNhomHeThong);
        }
        finally { AppSession.Current.Clear(); }
    }
}
