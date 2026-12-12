using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Web;
using HotelNoSQL.Desktop.Services;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Clients.SystemTests;

[Collection(ClientSystemCollection.Name)]
public class ThreeClientSystemTests
{
    private const string MatKhauKhach = "KhachWeb@2026";
    private readonly ClientSystemFixture _f;

    public ThreeClientSystemTests(ClientSystemFixture fixture) => _f = fixture;

    private static DateOnly HomNay => DateOnly.FromDateTime(DateTime.Now);


    private static async Task DangKyVaDangNhapWebAsync(TrinhDuyetWeb web, string hoTen, string soDT)
    {
        var dangKy = await web.GuiFormAsync("/Account/Register", "/Account/Register", new()
        {
            ["HoTen"] = hoTen, ["SoDT"] = soDT, ["Email"] = $"{soDT}@clients.test", ["MatKhau"] = MatKhauKhach
        });
        Assert.True(dangKy.Status == HttpStatusCode.Redirect && dangKy.ChuyenHuongToi!.Contains("/Account/Login"),
            $"Đăng ký Web thất bại: {(int)dangKy.Status} {dangKy.ChuyenHuongToi}");

        var dangNhap = await web.GuiFormAsync("/Account/Login", "/Account/Login", new()
        {
            ["TenDangNhap"] = soDT, ["MatKhau"] = MatKhauKhach, ["ReturnUrl"] = ""
        });
        Assert.True(dangNhap.Status == HttpStatusCode.Redirect, $"Đăng nhập Web thất bại: {(int)dangNhap.Status}");
    }

    private static async Task<string> DatPhongWebAsync(TrinhDuyetWeb web, string maLoai, DateOnly ngayNhan, DateOnly ngayTra)
    {
        var ketQua = await web.GuiFormAsync($"/Booking/Book?maLoai={maLoai}", "/Booking/Book", new()
        {
            ["MaLoai"] = maLoai, ["NgayNhan"] = ngayNhan.ToString("yyyy-MM-dd"), ["NgayTra"] = ngayTra.ToString("yyyy-MM-dd"), ["SoKhach"] = "1"
        });
        Assert.True(ketQua.Status == HttpStatusCode.Redirect && ketQua.ChuyenHuongToi!.Contains("/Booking/Confirmation"),
            $"Đặt phòng Web thất bại: {(int)ketQua.Status} {ketQua.ChuyenHuongToi}{Environment.NewLine}{TrichThongBao(ketQua.Html)}");
        return HttpUtility.ParseQueryString(new Uri(new Uri("https://localhost"), ketQua.ChuyenHuongToi).Query)["maPhieuDat"]!;
    }

    private static async Task XacNhanCocQuaLeTanAsync(HotelNoSQL.Desktop.Services.ApiClient leTan, string maPhieuDat)
    {
        await leTan.XacNhanDatCocAsync(maPhieuDat);
    }

    private static string TrichThongBao(string html)
    {
        var i = html.IndexOf("alert", StringComparison.Ordinal);
        return i < 0 ? "(không có alert)" : html.Substring(i, Math.Min(400, html.Length - i));
    }


    private static async Task<(string MaLoai, string MaPhong)> TaoLoaiPhongVaPhongDesktopAsync(ApiClient quanLy, string tenLoai, string tenPhong)
    {
        var loai = await quanLy.CreateRoomTypeAsync(new YeuCauLoaiPhong(tenLoai, 2, 500_000m, 100_000m));
        var phong = await quanLy.CreateRoomAsync(new YeuCauPhong(tenPhong, 6, loai.MaLoai, null));
        return (loai.MaLoai, phong.MaPhong);
    }


    [Fact]
    public async Task VongDoiKhach_DatTrenWeb_NhanTraPhongTrenDesktop_HaiBenThayNhauDung()
    {
        var quanLy = await _f.MoDesktopAsync("quanly");
        var leTan = await _f.MoDesktopAsync("letan");
        var (maLoai, maPhong) = await TaoLoaiPhongVaPhongDesktopAsync(quanLy, "K8D4 Vòng đời", "6101");
        const string soDT = "0395000101", hoTen = "Khách Web Vòng Đời";

        using var web = _f.MoTrinhDuyet();
        await DangKyVaDangNhapWebAsync(web, hoTen, soDT);
        var maPhieuDat = await DatPhongWebAsync(web, maLoai, HomNay, HomNay.AddDays(1));
        await XacNhanCocQuaLeTanAsync(leTan, maPhieuDat);

        var timThay = Assert.Single(await leTan.TimKiemPhieuDatAsync(soDT));
        Assert.Equal(maPhieuDat, timThay.MaPhieuDat);
        Assert.Equal("DA_XAC_NHAN", timThay.TrangThai);
        Assert.Equal(hoTen, timThay.HoTenKhach);
        var chiTiet = await leTan.GetChiTietPhieuDatAsync(maPhieuDat);
        Assert.Equal(maPhong, Assert.Single(chiTiet.PhongDaGiu).MaPhong);

        var nhan = await leTan.NhanPhongTheoPhieuAsync(maPhieuDat,
            new YeuCauNhanPhong(new List<string> { maPhong }, new List<ThongTinNhanPhong> { new(maPhong, "079200001011", 1) }));
        var luot = Assert.Single(await leTan.GetLuotDangOAsync(), x => x.MaPhieuNhan == nhan.MaPhieuNhan);
        Assert.Equal(hoTen, luot.HoTenKhach);

        var danhSach = await web.MoAsync("/Booking/MyBookings");
        Assert.Contains(maPhieuDat, danhSach.Html);
        Assert.Contains("Đã nhận phòng", danhSach.Html);
        var huy = await web.TheoChuyenHuongAsync(await web.GuiFormAsync($"/Booking/Detail?maPhieuDat={maPhieuDat}", "/Booking/Cancel", new() { ["maPhieuDat"] = maPhieuDat }));
        Assert.Contains("Đơn đã được nhận phòng, vui lòng liên hệ trực tiếp khách sạn để được hỗ trợ.", huy.Html);
        Assert.Equal("DA_NHAN_PHONG", (await leTan.GetChiTietPhieuDatAsync(maPhieuDat)).TrangThai);

        var tra = await leTan.TraPhongAsync(nhan.MaPhieuNhan, maPhong, false);
        var hoaDon = await leTan.GetHoaDonAsync(tra.MaHoaDon!);
        Assert.Equal(500_000m, hoaDon.TienPhong);
        Assert.Equal(250_000m, hoaDon.TienDaCoc);
        Assert.Equal(250_000m, hoaDon.ConNo);
        var sauThu = await leTan.ThanhToanAsync(hoaDon.MaHD, new YeuCauThanhToan("TIEN_MAT", hoaDon.ConNo, null));
        Assert.Equal("DA_THANH_TOAN", sauThu.TrangThaiThanhToan);
        Assert.Equal(0m, sauThu.ConNo);

        var (khachHoaDon, tinhTrangPhong) = await _f.DocCsdlAsync(async db => (
            await db.HoaDons.Where(x => x.MaHD == hoaDon.MaHD).Select(x => x.PhieuNhanPhong.Khach!.SoDT).SingleAsync(),
            await db.Phongs.Where(x => x.MaPhong == maPhong).Select(x => x.TinhTrang).SingleAsync()));
        Assert.Equal(soDT, khachHoaDon);
        Assert.Equal(TinhTrangPhong.VD, tinhTrangPhong);
    }

    [Fact]
    public async Task QuanLyTaoLoaiPhongTrenDesktop_KhachThayNgayTrenWeb_BaoTriThiHetPhong()
    {
        var quanLy = await _f.MoDesktopAsync("quanly");
        const string tenLoai = "K8D4 Suite Đồi Thông";
        var (maLoai, maPhong) = await TaoLoaiPhongVaPhongDesktopAsync(quanLy, tenLoai, "6201");

        using var web = _f.MoTrinhDuyet();
        Assert.Contains(tenLoai, (await web.MoAsync("/")).Html);
        var chiTiet = await web.MoAsync($"/Home/Detail?maLoai={maLoai}");
        Assert.Equal(HttpStatusCode.OK, chiTiet.Status);
        Assert.Contains(tenLoai, chiTiet.Html);

        var ngay = HomNay.AddDays(20);
        var urlTim = $"/Home/Search?ngayNhan={ngay:yyyy-MM-dd}&ngayTra={ngay.AddDays(1):yyyy-MM-dd}&soKhach=1";
        var truocBaoTri = await DocTonPhongApiAsync(maLoai, ngay);
        Assert.Equal(1, truocBaoTri);
        Assert.Contains(tenLoai, (await web.MoAsync(urlTim)).Html);

        await quanLy.CapNhatTinhTrangPhongAsync(maPhong, "OOO", "Hỏng điều hòa — K8D4");

        Assert.Equal(0, await DocTonPhongApiAsync(maLoai, ngay));
        using var webKhach = _f.MoTrinhDuyet();
        await DangKyVaDangNhapWebAsync(webKhach, "Khách Web Bảo Trì", "0395000201");
        var datHong = await webKhach.GuiFormAsync($"/Booking/Book?maLoai={maLoai}", "/Booking/Book", new()
        {
            ["MaLoai"] = maLoai, ["NgayNhan"] = ngay.ToString("yyyy-MM-dd"), ["NgayTra"] = ngay.AddDays(1).ToString("yyyy-MM-dd"), ["SoKhach"] = "1"
        });
        Assert.Equal(HttpStatusCode.OK, datHong.Status);
        Assert.Contains($"Loại phòng {tenLoai} chỉ còn 0 phòng trống", datHong.Html);
    }

    private async Task<int> DocTonPhongApiAsync(string maLoai, DateOnly ngay)
    {
        using var api = _f.ApiFactory.CreateClient();
        var json = await api.GetFromJsonAsync<JsonElement>($"/api/v1/room-types/availability?checkin={ngay:yyyy-MM-dd}&checkout={ngay.AddDays(1):yyyy-MM-dd}&guests=1");
        foreach (var x in json.GetProperty("data").EnumerateArray())
            if (x.GetProperty("maLoai").GetString() == maLoai)
                return x.GetProperty("soPhongTrong").GetInt32();
        return 0;
    }

    [Fact]
    public async Task KhachHuyTrenWeb_DesktopThayDaHuy_PhongDuocGiaiPhongChoKhachKhac()
    {
        var quanLy = await _f.MoDesktopAsync("quanly");
        var leTan = await _f.MoDesktopAsync("letan");
        var (maLoai, maPhong) = await TaoLoaiPhongVaPhongDesktopAsync(quanLy, "K8D4 Hủy phòng", "6301");
        var ngayDon = HomNay.AddDays(40);

        using var web = _f.MoTrinhDuyet();
        await DangKyVaDangNhapWebAsync(web, "Khách Web Hủy", "0395000301");
        var maPhieuDat = await DatPhongWebAsync(web, maLoai, ngayDon, ngayDon.AddDays(2));
        await XacNhanCocQuaLeTanAsync(leTan, maPhieuDat);

        var sauHuy = await web.TheoChuyenHuongAsync(await web.GuiFormAsync($"/Booking/Detail?maPhieuDat={maPhieuDat}", "/Booking/Cancel", new() { ["maPhieuDat"] = maPhieuDat }));
        Assert.Contains("Hủy đặt phòng thành công. Bạn sẽ được hoàn cọc", sauHuy.Html);
        Assert.Contains("500.000", sauHuy.Html);
        Assert.Contains("Đã hủy", sauHuy.Html);

        Assert.Equal("DA_HUY", (await leTan.GetChiTietPhieuDatAsync(maPhieuDat)).TrangThai);

        var khachKhac = await leTan.TaoKhachHangAsync(new YeuCauKhachHang("Khách quầy sau hủy", "0395000302", "079200003022", null, null));
        var datLai = await leTan.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", khachKhac.MaKhach, ngayDon, ngayDon.AddDays(2),
            new List<DongYeuCauDatPhong> { new(maLoai, 1) }, null));
        Assert.Equal(maPhong, Assert.Single((await leTan.GetChiTietPhieuDatAsync(datLai.MaPhieuDat)).PhongDaGiu).MaPhong);
    }

}
