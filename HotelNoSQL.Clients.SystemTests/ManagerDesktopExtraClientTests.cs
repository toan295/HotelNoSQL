using System.Net;
using HotelNoSQL.Desktop.Services;
using HotelNoSQL.Desktop.ViewModels;

namespace HotelNoSQL.Clients.SystemTests;

[Collection(ClientSystemCollection.Name)]
public class ManagerDesktopExtraClientTests
{
    private const string MatKhauSeed = "Demo@123";

    private readonly ClientSystemFixture _f;

    public ManagerDesktopExtraClientTests(ClientSystemFixture fixture) => _f = fixture;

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



    [Fact]
    public async Task D19_SuaPhieu_KiemTraDauVaoTruocKhiGoiApi_LeTanVaQuanLyCoMucSua()
    {
        try
        {
            var quanLy = await DangNhapAsync("quanly");
            var leTan = await DangNhapAsync("letan");
            var loai = await quanLy.CreateRoomTypeAsync(new YeuCauLoaiPhong("AUDIT D19E", 2, 500_000m, 100_000m));
            await quanLy.CreateRoomAsync(new YeuCauPhong("6605", 6, loai.MaLoai, null));
            var khach = await leTan.TaoKhachHangAsync(new YeuCauKhachHang("Khách Audit D19E", "0395660107", "079266010701", null, null));
            var phieu = await leTan.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", khach.MaKhach, HomNay.AddDays(45), HomNay.AddDays(46), [new(loai.MaLoai, 1)], null));

            var quanLyLai = await DangNhapAsync("quanly");
            var mh = new QuanLyDatPhongViewModel(quanLyLai, coTheThaoTac: false, coTheDuyet: true) { TuKhoa = "0395660107" };
            await mh.TaiCommand.ExecuteAsync(null);
            mh.PhieuDaChon = Assert.Single(mh.DanhSach);
            Assert.True(mh.CoTheSua);
            Assert.Equal(HomNay.AddDays(45).ToDateTime(TimeOnly.MinValue), mh.SuaNgayDon);
            Assert.Equal(HomNay.AddDays(46).ToDateTime(TimeOnly.MinValue), mh.SuaNgayTra);

            await mh.SuaPhieuCommand.ExecuteAsync(null);
            Assert.Contains("Chưa có thay đổi", mh.ThongBao);
            mh.SuaNgayDon = HomNay.AddDays(47).ToDateTime(TimeOnly.MinValue);
            mh.SuaNgayTra = HomNay.AddDays(47).ToDateTime(TimeOnly.MinValue);
            await mh.SuaPhieuCommand.ExecuteAsync(null);
            Assert.Contains("sau ngày đón", mh.ThongBao);
            mh.SuaNgayTra = HomNay.AddDays(49).ToDateTime(TimeOnly.MinValue);
            await mh.SuaPhieuCommand.ExecuteAsync(null);
            Assert.Contains("lý do", mh.ThongBao);
            Assert.Equal(HomNay.AddDays(45), (await quanLyLai.GetChiTietPhieuDatAsync(phieu.MaPhieuDat)).NgayDonDuKien);

            var leTanVm = new QuanLyDatPhongViewModel(leTan, coTheThaoTac: true, coTheDuyet: false) { TuKhoa = "0395660107" };
            await leTanVm.TaiCommand.ExecuteAsync(null);
            leTanVm.PhieuDaChon = Assert.Single(leTanVm.DanhSach);
            Assert.True(leTanVm.CoTheSua);

            var sau = await quanLyLai.SuaDatPhongAsync(phieu.MaPhieuDat, new YeuCauSuaDatPhong(HomNay.AddDays(47), HomNay.AddDays(49), null, "Audit D19E"));
            Assert.Equal(HomNay.AddDays(47), sau.NgayDonDuKien);
            Assert.Equal(1_000_000m, sau.TongTienDuKien);
        }
        finally
        {
            AppSession.Current.Clear();
        }
    }

}
