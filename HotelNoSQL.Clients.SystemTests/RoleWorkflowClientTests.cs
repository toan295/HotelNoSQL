using System.Net;
using HotelNoSQL.Desktop.Services;
using HotelNoSQL.Desktop.ViewModels;

namespace HotelNoSQL.Clients.SystemTests;

[Collection(ClientSystemCollection.Name)]
public class RoleWorkflowClientTests
{
    private const string MatKhauSeed = "Demo@123";

    private readonly ClientSystemFixture _f;

    public RoleWorkflowClientTests(ClientSystemFixture fixture) => _f = fixture;

    private static DateOnly HomNay => DateOnly.FromDateTime(DateTime.Now);

    private static async Task ChoAsync(Func<bool> dieuKien, string moTa)
    {
        for (var i = 0; i < 100 && !dieuKien(); i++)
            await Task.Delay(50);
        Assert.True(dieuKien(), $"Quá thời gian chờ: {moTa}");
    }


    [Fact]
    public async Task DangNhapDesktop_TaiKhoanKhachHang_BiTuChoiVaKhongConPhien()
    {
        var api = new ApiClient(_f.ApiFactory.CreateClient());
        var dangNhap = new DangNhapViewModel(api, AppSession.Current) { TenDangNhap = "0905123456" };
        var thanhCong = false;
        dangNhap.LoginSucceeded += () => thanhCong = true;
        try
        {
            await dangNhap.LoginCommand.ExecuteAsync(MatKhauSeed);

            Assert.False(thanhCong);
            Assert.False(dangNhap.DaDangNhap);
            Assert.Contains("không phải tài khoản nhân viên", dangNhap.ThongBao);
            Assert.Null(AppSession.Current.VaiTro);
            Assert.Null(AppSession.Current.AccessToken);
        }
        finally
        {
            AppSession.Current.Clear();
        }
    }


    [Fact]
    public async Task QuanLyDatPhong_LeTanXacNhanCocTienMat_QuanLyChiXem()
    {
        var (quanLy, leTan) = (await _f.MoDesktopAsync("quanly"), await _f.MoDesktopAsync("letan"));
        var loai = await quanLy.CreateRoomTypeAsync(new YeuCauLoaiPhong("AUDIT D19", 2, 500_000m, 100_000m));
        await quanLy.CreateRoomAsync(new YeuCauPhong("6501", 6, loai.MaLoai, null));
        var khach = await leTan.TaoKhachHangAsync(new YeuCauKhachHang("Khách Audit D19", "0395650101", "079265010101", null, null));
        var phieu = await leTan.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", khach.MaKhach, HomNay.AddDays(40), HomNay.AddDays(41),
            new List<DongYeuCauDatPhong> { new(loai.MaLoai, 1) }, null));

        var mh = new QuanLyDatPhongViewModel(leTan, coTheThaoTac: true) { TuKhoa = "0395650101" };
        await mh.TaiCommand.ExecuteAsync(null);
        var dong = Assert.Single(mh.DanhSach);
        Assert.Equal("CHO_XAC_NHAN", dong.TrangThai);
        Assert.Equal("Chờ xác nhận cọc", dong.TrangThaiHienThi);

        mh.PhieuDaChon = dong;
        Assert.True(mh.CoTheXacNhanCoc);
        Assert.True(mh.CoTheHuy);
        await ChoAsync(() => mh.PhongDaGiu.Count == 1, "tải danh sách phòng của phiếu");

        await mh.XacNhanCocCommand.ExecuteAsync(null);
        Assert.False(mh.ThongBaoLaLoi, mh.ThongBao);
        Assert.Equal("DA_XAC_NHAN", Assert.Single(mh.DanhSach).TrangThai);
        Assert.Equal("DA_XAC_NHAN", (await leTan.TimKiemPhieuDatAsync("0395650101")).Single().TrangThai);

        Assert.False(mh.CoTheXacNhanCoc);
        Assert.True(mh.CoTheHuy);

        var xemQuanLy = new QuanLyDatPhongViewModel(quanLy, coTheThaoTac: false) { TuKhoa = "0395650101" };
        await xemQuanLy.TaiCommand.ExecuteAsync(null);
        xemQuanLy.PhieuDaChon = Assert.Single(xemQuanLy.DanhSach);
        Assert.True(xemQuanLy.CheDoChiXem);
        Assert.False(xemQuanLy.CoTheXacNhanCoc);
        Assert.False(xemQuanLy.CoTheHuy);
        var loi = await Assert.ThrowsAsync<LoiYeuCauApi>(() => quanLy.XacNhanDatCocAsync(dong.MaPhieuDat));
        Assert.Equal(HttpStatusCode.Forbidden, loi.StatusCode);
    }



    [Fact]
    public async Task PhanQuyen_QuanLyMoKhoaVaDatLaiMatKhauNhanVien()
    {
        var quanLy = await _f.MoDesktopAsync("quanly");
        var anonymous = new ApiClient(_f.ApiFactory.CreateClient());
        try
        {
            for (var i = 0; i < 5; i++)
                await Assert.ThrowsAsync<LoiYeuCauApi>(() => anonymous.LoginAsync("letan2", "sai-mat-khau"));

            var mh = new PhanQuyenViewModel(quanLy);
            await ChoAsync(() => mh.NhanVien.Any(x => x.MaNV == "NV05"), "tải danh sách nhân viên");
            var nv05 = mh.NhanVien.Single(x => x.MaNV == "NV05");
            Assert.True(nv05.BiKhoa);
            Assert.Equal("Bị khóa", nv05.TrangThaiHienThi);

            mh.NhanVienDaChon = nv05;
            await mh.MoKhoaCommand.ExecuteAsync(null);
            await ChoAsync(() => mh.NhanVien.Any(x => x.MaNV == "NV05" && !x.BiKhoa), "làm mới trạng thái tài khoản");
            var dangNhap = await anonymous.LoginAsync("letan2", MatKhauSeed);
            Assert.False(string.IsNullOrEmpty(dangNhap.AccessToken));

            mh.NhanVienDaChon = mh.NhanVien.Single(x => x.MaNV == "NV05");
            mh.MoDatMatKhauCommand.Execute(null);
            Assert.True(mh.DangDatMatKhau);
            mh.MatKhauTam = "ngan";
            await mh.LuuMatKhauCommand.ExecuteAsync(null);
            Assert.True(mh.DangDatMatKhau);
            Assert.Contains("ít nhất", mh.ThongBao);

            mh.MatKhauTam = "MatKhauTam@2026";
            await mh.LuuMatKhauCommand.ExecuteAsync(null);
            Assert.False(mh.DangDatMatKhau);
            await Assert.ThrowsAsync<LoiYeuCauApi>(() => anonymous.LoginAsync("letan2", MatKhauSeed));
            Assert.False(string.IsNullOrEmpty((await anonymous.LoginAsync("letan2", "MatKhauTam@2026")).AccessToken));
        }
        finally
        {
            await quanLy.DatLaiMatKhauNhanVienAsync("NV05", MatKhauSeed);
        }
    }


    [Fact]
    public async Task DoiMatKhau_NhanVienTuDoi_PhienCuHetHieuLucVaDangNhapBangMatKhauMoi()
    {
        var quanLy = await _f.MoDesktopAsync("quanly");
        var nhanVien = await _f.MoDesktopAsync("letan2");
        var anonymous = new ApiClient(_f.ApiFactory.CreateClient());
        try
        {
            var mh = new DoiMatKhauViewModel(nhanVien);
            var daDoi = false;
            mh.DaDoiMatKhau += () => daDoi = true;

            Assert.False(await mh.DoiAsync("", "MatKhauMoi@2026", "MatKhauMoi@2026"));
            Assert.False(await mh.DoiAsync(MatKhauSeed, "ngan", "ngan"));
            Assert.False(await mh.DoiAsync(MatKhauSeed, "MatKhauMoi@2026", "khac-nhau-hoan-toan"));
            Assert.False(await mh.DoiAsync(MatKhauSeed, MatKhauSeed, MatKhauSeed));
            Assert.False(await mh.DoiAsync("mat-khau-sai-123", "MatKhauMoi@2026", "MatKhauMoi@2026"));
            Assert.True(mh.ThongBaoLaLoi);
            Assert.False(daDoi);

            Assert.True(await mh.DoiAsync(MatKhauSeed, "MatKhauMoi@2026", "MatKhauMoi@2026"));
            Assert.True(daDoi);
            Assert.False(mh.ThongBaoLaLoi);

            await Assert.ThrowsAsync<LoiYeuCauApi>(() => anonymous.LoginAsync("letan2", MatKhauSeed));
            Assert.False(string.IsNullOrEmpty((await anonymous.LoginAsync("letan2", "MatKhauMoi@2026")).AccessToken));
        }
        finally
        {
            await quanLy.DatLaiMatKhauNhanVienAsync("NV05", MatKhauSeed);
        }
    }



    private async Task<ManHinhChinhViewModel> DangNhapVaoKhungAsync(string tenDangNhap)
    {
        var api = new ApiClient(_f.ApiFactory.CreateClient());
        var khung = new ManHinhChinhViewModel(api, AppSession.Current);
        var dangNhap = Assert.IsType<DangNhapViewModel>(khung.CurrentViewModel);
        dangNhap.TenDangNhap = tenDangNhap;
        await dangNhap.LoginCommand.ExecuteAsync(MatKhauSeed);
        Assert.True(khung.DaDangNhap, dangNhap.ThongBao);
        return khung;
    }

}
