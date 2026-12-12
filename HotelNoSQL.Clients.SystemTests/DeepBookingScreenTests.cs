using HotelNoSQL.Desktop.Services;
using HotelNoSQL.Desktop.ViewModels;

namespace HotelNoSQL.Clients.SystemTests;

[Collection(ClientSystemCollection.Name)]
public class DeepBookingScreenTests
{
    private readonly ClientSystemFixture _f;
    public DeepBookingScreenTests(ClientSystemFixture f) => _f = f;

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

    private static async Task ChoAsync(Func<bool> dk, string moTa, int giay = 8)
    {
        for (var i = 0; i < giay * 20 && !dk(); i++) await Task.Delay(50);
        Assert.True(dk(), "Quá thời gian chờ: " + moTa);
    }

    private static Func<string, string, bool> DatXacNhan(bool dongY)
    {
        var cu = HopThoai.XacNhan;
        HopThoai.XacNhan = (_, _) => dongY;
        return cu;
    }

    private sealed record Phieu(string MaPhieuDat, string Sdt);

    private async Task<(QuanLyDatPhongViewModel Mh, ApiClient Lt, Phieu P)> DungAsync(bool leTanLamViec, int dauNgay = 130, bool coc = false)
    {
        var lt = await DangNhapAsync("letan");
        var ql = await DangNhapAsync("quanly");
        var loai = await ql.CreateRoomTypeAsync(new YeuCauLoaiPhong("PDV " + So(6), 2, 500_000m, 0m));
        for (var i = 0; i < 2; i++) await ql.CreateRoomAsync(new YeuCauPhong("P" + So(6), 6, loai.MaLoai, null));
        var sdt = "0398" + So(6);
        var khach = await lt.TaoKhachHangAsync(new YeuCauKhachHang("Khách phiếu " + So(4), sdt, "0797" + So(8), null, null));
        var phieu = await lt.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", khach.MaKhach, HomNay.AddDays(dauNgay), HomNay.AddDays(dauNgay + 2), [new(loai.MaLoai, 1)], null));
        if (coc) await lt.XacNhanDatCocAsync(phieu.MaPhieuDat);
        var dung = leTanLamViec ? lt : ql;
        await DangNhapAsync(leTanLamViec ? "letan" : "quanly");
        var mh = new QuanLyDatPhongViewModel(dung, coTheThaoTac: leTanLamViec, coTheDuyet: !leTanLamViec) { TuKhoa = sdt };
        await mh.TaiCommand.ExecuteAsync(null);
        mh.PhieuDaChon = Assert.Single(mh.DanhSach);
        await ChoAsync(() => mh.TongQuan is not null && mh.PhongCoTheDoi.Count > 1, "tải chi tiết phiếu");
        return (mh, lt, new Phieu(phieu.MaPhieuDat, sdt));
    }

    [Fact]
    public async Task PD02_XacNhanCoc_LeTanThuTienMat_KhongThuHaiLan()
    {
        var cu = DatXacNhan(true);
        try
        {
            var (mh, lt, p) = await DungAsync(true);
            Assert.True(mh.CoTheXacNhanCoc);
            await mh.XacNhanCocCommand.ExecuteAsync(null);
            Assert.False(mh.ThongBaoLaLoi, mh.ThongBao);
            Assert.Equal("DA_XAC_NHAN", (await lt.GetChiTietPhieuDatAsync(p.MaPhieuDat)).TrangThai);
            Assert.False(mh.CoTheXacNhanCoc);
            await mh.XacNhanCocCommand.ExecuteAsync(null);
            Assert.Equal("DA_XAC_NHAN", (await lt.GetChiTietPhieuDatAsync(p.MaPhieuDat)).TrangThai);
        }
        finally { HopThoai.XacNhan = cu; AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task PD03_SuaPhieu_QuaHopThoai_TuChoiKhongLuu_DongYDoiNgayRoiDoiPhong()
    {
        var cu = DatXacNhan(false);
        try
        {
            var (mh, lt, p) = await DungAsync(false, coc: true);
            var phongCu = mh.PhongCoTheDoi[1];
            mh.SuaNgayDon = HomNay.AddDays(131).ToDateTime(TimeOnly.MinValue);
            mh.LyDoSua = "";
            await mh.SuaPhieuCommand.ExecuteAsync(null);
            Assert.Contains("lý do", mh.ThongBao);

            mh.LyDoSua = "Khách đổi lịch";
            await mh.SuaPhieuCommand.ExecuteAsync(null);
            Assert.Equal(HomNay.AddDays(130), (await lt.GetChiTietPhieuDatAsync(p.MaPhieuDat)).NgayDonDuKien);

            HopThoai.XacNhan = (_, _) => true;
            await mh.SuaPhieuCommand.ExecuteAsync(null);
            Assert.False(mh.ThongBaoLaLoi, mh.ThongBao);
            Assert.Contains("Đã sửa phiếu", mh.ThongBao);
            Assert.Equal(HomNay.AddDays(131), (await lt.GetChiTietPhieuDatAsync(p.MaPhieuDat)).NgayDonDuKien);

            await ChoAsync(() => mh.PhieuDaChon is not null && mh.PhongCoTheDoi.Count > 1 && mh.TongQuan is not null, "tải lại sau khi sửa");
            mh.PhongCanDoiChon = mh.PhongCoTheDoi[1];
            await ChoAsync(() => mh.PhongTrongDeDoi.Count > 0, "tải phòng đổi được");
            mh.PhongMoiDaChon = mh.PhongTrongDeDoi[0];
            var phongMoi = mh.PhongMoiDaChon.MaPhong;
            mh.LyDoSua = "Khách muốn phòng khác";
            await mh.SuaPhieuCommand.ExecuteAsync(null);
            Assert.False(mh.ThongBaoLaLoi, mh.ThongBao);
            Assert.Equal(phongMoi, (await lt.GetChiTietPhieuDatAsync(p.MaPhieuDat)).PhongDaGiu.Single().MaPhong);
            Assert.NotEqual(phongCu.MaPhong, phongMoi);
        }
        finally { HopThoai.XacNhan = cu; AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task PD04_HuyPhieu_QuanLyBatBuocLyDo_TuChoiHopThoaiKhongHuy_DongYThiHuy()
    {
        var cu = DatXacNhan(false);
        try
        {
            var (mh, lt, p) = await DungAsync(false);
            Assert.True(mh.LyDoBatBuoc);
            mh.LyDoHuy = "";
            await mh.HuyPhieuCommand.ExecuteAsync(null);
            Assert.Contains("lý do", mh.ThongBao);
            mh.LyDoHuy = "Khách báo hủy";
            await mh.HuyPhieuCommand.ExecuteAsync(null);
            Assert.Equal("CHO_XAC_NHAN", (await lt.GetChiTietPhieuDatAsync(p.MaPhieuDat)).TrangThai);
            HopThoai.XacNhan = (_, _) => true;
            await mh.HuyPhieuCommand.ExecuteAsync(null);
            Assert.False(mh.ThongBaoLaLoi, mh.ThongBao);
            Assert.Equal("DA_HUY", (await lt.GetChiTietPhieuDatAsync(p.MaPhieuDat)).TrangThai);
        }
        finally { HopThoai.XacNhan = cu; AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task PD05_NguoiOCung_ThemXoaQuaGiaoDien_VuotSucChuaBiTuChoiThongBaoRo()
    {
        var cu = DatXacNhan(true);
        try
        {
            var (mh, lt, p) = await DungAsync(true);
            mh.TenKhachDiCungMoi = "";
            await mh.ThemKhachDiCungCommand.ExecuteAsync(null);
            Assert.Contains("họ tên", mh.ThongBao);
            for (var i = 1; i <= 2; i++)
            {
                mh.TenKhachDiCungMoi = "Người đi cùng " + i;
                await mh.ThemKhachDiCungCommand.ExecuteAsync(null);
                Assert.False(mh.ThongBaoLaLoi, mh.ThongBao);
            }
            await ChoAsync(() => mh.KhachDiCung.Count == 2, "danh sách người ở cùng");
            mh.TenKhachDiCungMoi = "Người thừa";
            await mh.ThemKhachDiCungCommand.ExecuteAsync(null);
            Assert.True(mh.ThongBaoLaLoi);
            Assert.Contains("tối đa", mh.ThongBao);
            Assert.Equal(2, (await lt.GetChiTietPhieuDatAsync(p.MaPhieuDat)).KhachDiCung.Count);

            mh.KhachDiCungDaChon = mh.KhachDiCung[0];
            await mh.XoaKhachDiCungCommand.ExecuteAsync(null);
            Assert.False(mh.ThongBaoLaLoi, mh.ThongBao);
            Assert.Single((await lt.GetChiTietPhieuDatAsync(p.MaPhieuDat)).KhachDiCung);
        }
        finally { HopThoai.XacNhan = cu; AppSession.Current.Clear(); }
    }
}
