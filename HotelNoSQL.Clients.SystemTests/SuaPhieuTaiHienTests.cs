using HotelNoSQL.Desktop.Services;
using HotelNoSQL.Desktop.ViewModels;

namespace HotelNoSQL.Clients.SystemTests;

[Collection(ClientSystemCollection.Name)]
public class SuaPhieuTaiHienTests
{
    private readonly ClientSystemFixture _f;
    public SuaPhieuTaiHienTests(ClientSystemFixture f) => _f = f;
    private static readonly Random Ngau = new();
    private static string So(int n) { lock (Ngau) return string.Concat(Enumerable.Range(0, n).Select(_ => Ngau.Next(10))); }
    private static DateOnly HomNay => DateOnly.FromDateTime(DateTime.Now);

    private async Task<ApiClient> DangNhapAsync(string ten)
    {
        var api = new ApiClient(_f.ApiFactory.CreateClient());
        var kq = await api.LoginAsync(ten, "Demo@123");
        api.SetAccessToken(kq.AccessToken);
        AppSession.Current.Start(kq.AccessToken, kq.RefreshToken);
        AppSession.Current.DatQuyen((await api.GetQuyenCuaToiAsync()).Quyen);
        return api;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task XemTruoc_Roi_SuaThat_DoiNgayVaDoiPhong(bool daCoc)
    {
        var lt = await DangNhapAsync("letan");
        var ql = await DangNhapAsync("quanly");
        var sfx = daCoc ? "B" : "A";
        var loai = await ql.CreateRoomTypeAsync(new YeuCauLoaiPhong("TAI HIEN " + sfx + So(5), 2, 500_000m, 0m));
        await ql.CreateRoomAsync(new YeuCauPhong("T" + So(6), 6, loai.MaLoai, null));
        await ql.CreateRoomAsync(new YeuCauPhong("T" + So(6), 6, loai.MaLoai, null));
        var khach = await lt.TaoKhachHangAsync(new YeuCauKhachHang("Khách tái hiện " + sfx, "0395" + So(6), "0792" + So(8), null, null));
        var phieu = await lt.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", khach.MaKhach, HomNay.AddDays(50), HomNay.AddDays(52), [new(loai.MaLoai, 1)], null));
        if (daCoc) await lt.XacNhanDatCocAsync(phieu.MaPhieuDat);

        var yc = new YeuCauSuaDatPhong(HomNay.AddDays(51), HomNay.AddDays(52), null, "Khách đổi ngày");
        var xem = await ql.XemTruocSuaDatPhongAsync(phieu.MaPhieuDat, yc);
        Assert.Equal(1, xem.SoDemMoi);
        Assert.Equal(HomNay.AddDays(50), (await ql.GetChiTietPhieuDatAsync(phieu.MaPhieuDat)).NgayDonDuKien);
        var sau = await ql.SuaDatPhongAsync(phieu.MaPhieuDat, yc);
        Assert.Equal(HomNay.AddDays(51), sau.NgayDonDuKien);

        var ct = await ql.GetChiTietPhieuDatAsync(phieu.MaPhieuDat);
        var cu = ct.PhongDaGiu[0].MaPhong;
        var ds = await ql.GetPhongDoiDuocAsync(phieu.MaPhieuDat, cu, HomNay.AddDays(51), HomNay.AddDays(52));
        Assert.NotEmpty(ds);
        var yc2 = new YeuCauSuaDatPhong(null, null, [new YeuCauDoiPhongDat(cu, ds[0].MaPhong, null)], "Khách đổi phòng");
        await ql.XemTruocSuaDatPhongAsync(phieu.MaPhieuDat, yc2);
        Assert.Equal(cu, (await ql.GetChiTietPhieuDatAsync(phieu.MaPhieuDat)).PhongDaGiu[0].MaPhong);
        var sau2 = await ql.SuaDatPhongAsync(phieu.MaPhieuDat, yc2);
        Assert.Equal(ds[0].MaPhong, (await ql.GetChiTietPhieuDatAsync(phieu.MaPhieuDat)).PhongDaGiu[0].MaPhong);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ViewModel_ChonPhieu_ThayDoiNgayVaPhong_KhongBaoLoiGoiY(bool daCoc)
    {
        var lt = await DangNhapAsync("letan");
        var ql = await DangNhapAsync("quanly");
        var sfx = daCoc ? "D" : "C";
        var loai = await ql.CreateRoomTypeAsync(new YeuCauLoaiPhong("TAI HIEN " + sfx + So(5), 2, 500_000m, 0m));
        await ql.CreateRoomAsync(new YeuCauPhong("T" + So(6), 6, loai.MaLoai, null));
        await ql.CreateRoomAsync(new YeuCauPhong("T" + So(6), 6, loai.MaLoai, null));
        var sdt = "0395" + So(6);
        var khach = await lt.TaoKhachHangAsync(new YeuCauKhachHang("Khách tái hiện " + sfx, sdt, "0792" + So(8), null, null));
        var phieu = await lt.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", khach.MaKhach, HomNay.AddDays(60), HomNay.AddDays(62), [new(loai.MaLoai, 1)], null));
        if (daCoc) await lt.XacNhanDatCocAsync(phieu.MaPhieuDat);

        var vm = new QuanLyDatPhongViewModel(ql, coTheThaoTac: false, coTheDuyet: true) { TuKhoa = sdt };
        await vm.TaiCommand.ExecuteAsync(null);
        vm.PhieuDaChon = Assert.Single(vm.DanhSach);
        await Task.Delay(800);
        Assert.NotEmpty(vm.PhongCoTheDoi.Skip(1));

        vm.SuaNgayDon = HomNay.AddDays(61).ToDateTime(TimeOnly.MinValue);
        await Task.Delay(500);
        vm.PhongCanDoiChon = vm.PhongCoTheDoi[1];
        await Task.Delay(800);
        Assert.DoesNotContain("không thuộc phiếu", vm.GoiYDoiPhong);
        Assert.NotEmpty(vm.PhongTrongDeDoi);
        vm.PhongMoiDaChon = vm.PhongTrongDeDoi[0];

        var yc = new YeuCauSuaDatPhong(HomNay.AddDays(61), HomNay.AddDays(62), [new YeuCauDoiPhongDat(vm.PhongCanDoi!.MaPhong, vm.PhongMoiDaChon!.MaPhong, null)], "Khách đổi cả ngày lẫn phòng");
        var xem = await ql.XemTruocSuaDatPhongAsync(phieu.MaPhieuDat, yc);
        var sau = await ql.SuaDatPhongAsync(phieu.MaPhieuDat, yc);
        Assert.Equal(HomNay.AddDays(61), sau.NgayDonDuKien);
    }
}
