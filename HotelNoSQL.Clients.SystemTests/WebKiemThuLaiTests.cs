using System.Net;
using System.Net.Http;
using HotelNoSQL.Desktop.Services;
using HotelNoSQL.Web.Filters;
using HotelNoSQL.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebApiClient = HotelNoSQL.Web.Services.ApiClient;

namespace HotelNoSQL.Clients.SystemTests;

[Collection(ClientSystemCollection.Name)]
public class WebKiemThuLaiTests
{
    private const string MatKhau = "KhachWeb@2026";
    private readonly ClientSystemFixture _f;

    public WebKiemThuLaiTests(ClientSystemFixture fixture) => _f = fixture;

    private static DateOnly HomNay => DateOnly.FromDateTime(DateTime.Now);
    private static string Ngay(DateOnly d) => d.ToString("yyyy-MM-dd");

    private async Task<(string MaLoai, string TenLoai)> TaoLoaiAsync(string ten, params string[] phongs)
    {
        var quanLy = await _f.MoDesktopAsync("quanly");
        var loai = await quanLy.CreateRoomTypeAsync(new YeuCauLoaiPhong(ten, 2, 500_000m, 100_000m));
        foreach (var p in phongs) await quanLy.CreateRoomAsync(new YeuCauPhong(p, 9, loai.MaLoai, null));
        return (loai.MaLoai, loai.TenLoai);
    }

    private static async Task<TrinhDuyetWeb.Trang> DangKyAsync(TrinhDuyetWeb web, string hoTen, string soDT, string matKhau = MatKhau)
        => await web.GuiFormAsync("/Account/Register", "/Account/Register", new() { ["HoTen"] = hoTen, ["SoDT"] = soDT, ["Email"] = $"{soDT}@wrt.test", ["MatKhau"] = matKhau });

    private static async Task<TrinhDuyetWeb.Trang> DangNhapAsync(TrinhDuyetWeb web, string tenDangNhap)
        => await web.GuiFormAsync("/Account/Login", "/Account/Login", new() { ["TenDangNhap"] = tenDangNhap, ["MatKhau"] = MatKhau, ["ReturnUrl"] = "" });

    private async Task<TrinhDuyetWeb> KhachMoiAsync(string soDT, string hoTen = "Khách Kiểm Lại")
    {
        var web = _f.MoTrinhDuyet();
        var dk = await DangKyAsync(web, hoTen, soDT);
        Assert.True(dk.Status == HttpStatusCode.Redirect, $"Đăng ký thất bại: {(int)dk.Status}");
        var dn = await DangNhapAsync(web, soDT);
        Assert.True(dn.Status == HttpStatusCode.Redirect, $"Đăng nhập thất bại: {(int)dn.Status}");
        return web;
    }

    private Task<int> DemPhieuAsync(string soDT)
        => _f.DocCsdlAsync(async c =>
        {
            var ma = await c.Khachs.Where(k => k.SoDT == soDT).Select(k => k.MaKhach).SingleAsync();
            return await c.PhieuDatPhongs.CountAsync(p => p.MaKhach == ma);
        });

    private static string MaPhieuTuUrl(string url) => System.Web.HttpUtility.ParseQueryString(new Uri(new Uri("https://localhost"), url).Query)["maPhieuDat"]!;


    [Fact]
    public async Task W01_SoKhach_DatCaNhan_VuotSucChuaBiChan_HopLeDuocLuuVaoPhieu()
    {
        var (maLoai, tenLoai) = await TaoLoaiAsync("WRT W01", "6901", "6902");
        var web = await KhachMoiAsync("0395770001");
        var nhan = HomNay.AddDays(80);

        Task<TrinhDuyetWeb.Trang> Dat(string soKhach) => web.GuiFormAsync($"/Booking/Book?maLoai={maLoai}", "/Booking/Book", new()
            { ["MaLoai"] = maLoai, ["NgayNhan"] = Ngay(nhan), ["NgayTra"] = Ngay(nhan.AddDays(1)), ["SoKhach"] = soKhach });

        var vuot = await Dat("15");
        Assert.Equal(HttpStatusCode.OK, vuot.Status);
        var vuotSucChua = await Dat("5");
        Assert.Equal(HttpStatusCode.OK, vuotSucChua.Status);
        Assert.Contains("chứa tối đa 3 khách", vuotSucChua.Html);
        Assert.Equal(0, await DemPhieuAsync("0395770001"));

        var ok = await Dat("3");
        Assert.True(ok.Status == HttpStatusCode.Redirect && ok.ChuyenHuongToi!.Contains("/Booking/Confirmation"), $"{(int)ok.Status} {ok.ChuyenHuongToi}");
        var chiTiet = await web.MoAsync(ok.ChuyenHuongToi!);
        Assert.Contains("3", chiTiet.Html);
        var soKhachDaLuu = await _f.DocCsdlAsync(c => c.PhieuDatPhongs.Where(p => p.MaPhieuDat == MaPhieuTuUrl(ok.ChuyenHuongToi!)).Select(p => p.SoKhach).SingleAsync());
        Assert.Equal(3, soKhachDaLuu);
        _ = tenLoai;
    }

    [Fact]
    public async Task W01_SoKhach_DatDoan_TinhGopTheoCaPhieu()
    {
        var (maLoai, _) = await TaoLoaiAsync("WRT W01 Đoàn", "6911", "6912");
        var web = await KhachMoiAsync("0395770002");
        var nhan = HomNay.AddDays(82);
        Task<TrinhDuyetWeb.Trang> Dat(string soKhach) => web.GuiFormAsync("/Booking/BookGroup", "/Booking/BookGroup", new()
        {
            ["NgayNhan"] = Ngay(nhan), ["NgayTra"] = Ngay(nhan.AddDays(1)), ["SoKhach"] = soKhach,
            ["PhongCanDat[0].MaLoai"] = maLoai, ["PhongCanDat[0].SoLuong"] = "2"
        });

        var vuot = await Dat("7");
        Assert.Equal(HttpStatusCode.OK, vuot.Status);
        Assert.Contains("chứa tối đa 6 khách", vuot.Html);
        var thieu = await web.GuiFormAsync("/Booking/BookGroup", "/Booking/BookGroup", new()
        {
            ["NgayNhan"] = Ngay(nhan), ["NgayTra"] = Ngay(nhan.AddDays(1)), ["SoKhach"] = "", ["PhongCanDat[0].MaLoai"] = maLoai, ["PhongCanDat[0].SoLuong"] = "2"
        });
        Assert.Equal(HttpStatusCode.OK, thieu.Status);
        Assert.Contains("Vui lòng nhập số khách", thieu.Html);
        Assert.Equal(0, await DemPhieuAsync("0395770002"));

        var ok = await Dat("6");
        Assert.True(ok.Status == HttpStatusCode.Redirect, $"{(int)ok.Status}");
        Assert.Equal(6, await _f.DocCsdlAsync(c => c.PhieuDatPhongs.Where(p => p.MaPhieuDat == MaPhieuTuUrl(ok.ChuyenHuongToi!)).Select(p => p.SoKhach).SingleAsync()));
    }

    [Fact]
    public async Task W05_BamDup_HaiRequestCungLuc_ChiMotPhieu_KeCaKhacPhienVaSauKhiXong()
    {
        var (maLoai, _) = await TaoLoaiAsync("WRT W05", "6921", "6922", "6923");
        var web = await KhachMoiAsync("0395770003");
        var nhan = HomNay.AddDays(84);
        var truong = new Dictionary<string, string> { ["MaLoai"] = maLoai, ["NgayNhan"] = Ngay(nhan), ["NgayTra"] = Ngay(nhan.AddDays(2)), ["SoKhach"] = "2" };
        Task<TrinhDuyetWeb.Trang> Gui(TrinhDuyetWeb w) => w.GuiFormAsync($"/Booking/Book?maLoai={maLoai}", "/Booking/Book", new(truong));

        var cacLan = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Gui(web)));
        Assert.All(cacLan, x => Assert.True(x.Status == HttpStatusCode.Redirect && x.ChuyenHuongToi!.Contains("/Booking/Confirmation"), $"{(int)x.Status}"));
        Assert.Single(cacLan.Select(x => MaPhieuTuUrl(x.ChuyenHuongToi!)).Distinct());
        Assert.Equal(1, await DemPhieuAsync("0395770003"));

        var sau = await Gui(web);
        Assert.Equal(MaPhieuTuUrl(cacLan[0].ChuyenHuongToi!), MaPhieuTuUrl(sau.ChuyenHuongToi!));
        Assert.Equal(1, await DemPhieuAsync("0395770003"));

        var web2 = _f.MoTrinhDuyet();
        var dn2 = await DangNhapAsync(web2, "0395770003");
        Assert.Equal(HttpStatusCode.Redirect, dn2.Status);
        var nhan2 = HomNay.AddDays(88);
        var truong2 = new Dictionary<string, string>(truong) { ["NgayNhan"] = Ngay(nhan2), ["NgayTra"] = Ngay(nhan2.AddDays(2)) };
        var haiPhien = await Task.WhenAll(web.GuiFormAsync($"/Booking/Book?maLoai={maLoai}", "/Booking/Book", truong2), web2.GuiFormAsync($"/Booking/Book?maLoai={maLoai}", "/Booking/Book", truong2));
        Assert.Equal(MaPhieuTuUrl(haiPhien[0].ChuyenHuongToi!), MaPhieuTuUrl(haiPhien[1].ChuyenHuongToi!));
        Assert.Equal(2, await DemPhieuAsync("0395770003"));
    }


    [Fact]
    public async Task W02_ChenDuongDanVaoLoiGoiApi_BiChan404_VaKhongGoiEndpointKhac()
    {
        var web = await KhachMoiAsync("0395770004");
        foreach (var url in new[]
                 {
                     "/Booking/Detail?maPhieuDat=../users/me", "/Booking/Confirmation?maPhieuDat=..%2Fusers%2Fme", "/Home/Detail?maLoai=LP01?x=1&y",
                     "/Home/Detail?maLoai=..%2F..%2Fusers%2Fme", "/Payment/Transfer?maGiaoDich=../auth/logout"
                 })
            Assert.Equal(HttpStatusCode.NotFound, (await web.MoAsync(url)).Status);

        var huy = await web.GuiFormAsync("/Booking/BookGroup", "/Booking/Cancel", new() { ["maPhieuDat"] = "../../../api/v1/auth/logout?x=" });
        Assert.Equal(HttpStatusCode.NotFound, huy.Status);
        var huyGd = await web.GuiFormAsync("/Booking/BookGroup", "/Payment/Cancel", new() { ["maGiaoDich"] = "../../auth/logout", ["maPhieuDat"] = "BK20260101-0001" });
        Assert.Equal(HttpStatusCode.NotFound, huyGd.Status);

        var conToken = await _f.DocCsdlAsync(c => c.TaiKhoans.Where(t => t.TenDN == "0395770004").Select(t => t.RefreshToken).SingleAsync());
        Assert.False(string.IsNullOrEmpty(conToken));
        Assert.Equal(HttpStatusCode.OK, (await web.MoAsync("/Booking/MyBookings")).Status);
    }

    [Fact]
    public async Task W06_ThieuThamSo_KhongLoi500()
    {
        var web = await KhachMoiAsync("0395770005");
        foreach (var url in new[] { "/Home/Detail", "/Booking/Book", "/Payment/Transfer", "/Booking/Confirmation", "/Booking/Detail" })
        {
            var tg = await web.MoAsync(url);
            Assert.True((int)tg.Status is 302 or 404, $"{url} → {(int)tg.Status}");
        }
        Assert.Equal("/Home/Search", (await web.MoAsync("/Booking/Book")).ChuyenHuongToi);
    }

    [Fact]
    public async Task W22_MoiPhuongThucVaoTrangChu_KhongDuoc200_VaDangXuatThuHoiRefreshToken()
    {
        using var client = _f.WebFactory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using (var trace = await client.SendAsync(new HttpRequestMessage(HttpMethod.Trace, "/")))
            Assert.NotEqual(HttpStatusCode.OK, trace.StatusCode);
        using (var del = await client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/")))
            Assert.NotEqual(HttpStatusCode.OK, del.StatusCode);
        using (var post = await client.PostAsync("/", new StringContent("")))
            Assert.NotEqual(HttpStatusCode.OK, post.StatusCode);

        var web = await KhachMoiAsync("0395770006");
        Assert.False(string.IsNullOrEmpty(await _f.DocCsdlAsync(c => c.TaiKhoans.Where(t => t.TenDN == "0395770006").Select(t => t.RefreshToken).SingleAsync())));
        var thoat = await web.GuiFormAsync("/Booking/BookGroup", "/Account/Logout", new());
        Assert.Equal(HttpStatusCode.Redirect, thoat.Status);
        Assert.True(string.IsNullOrEmpty(await _f.DocCsdlAsync(c => c.TaiKhoans.Where(t => t.TenDN == "0395770006").Select(t => t.RefreshToken).SingleAsync())), "đăng xuất phải thu hồi refresh token ở API");
        Assert.Equal(HttpStatusCode.Redirect, (await web.MoAsync("/Booking/MyBookings")).Status);
    }


    [Fact]
    public async Task W03_DoiSdtOHoSo_DangNhapDuocBangSdtMoi_VaSdtGocKhongCapLaiChoNguoiKhac()
    {
        var web = await KhachMoiAsync("0395770007");
        var doi = await web.GuiFormAsync("/Account/Profile", "/Account/Profile", new() { ["HoTen"] = "Khách Kiểm Lại", ["SoDT"] = "0395770008", ["Email"] = "0395770007@wrt.test", ["DiaChi"] = "Hà Nội" });
        Assert.Equal(HttpStatusCode.OK, doi.Status);
        Assert.Contains("Cập nhật hồ sơ thành công", doi.Html);

        var moi = _f.MoTrinhDuyet();
        Assert.Equal(HttpStatusCode.Redirect, (await DangNhapAsync(moi, "0395770008")).Status);
        var cu = _f.MoTrinhDuyet();
        Assert.Equal(HttpStatusCode.Redirect, (await DangNhapAsync(cu, "0395770007")).Status);

        var nguoiKhac = _f.MoTrinhDuyet();
        var dk = await DangKyAsync(nguoiKhac, "Người Khác", "0395770007");
        Assert.Equal(HttpStatusCode.OK, dk.Status);
        Assert.Contains("đã", dk.Html);
    }

    [Fact]
    public async Task W07_W14_DangKy_MatKhauQuaDaiVaHoTenVoNghiaBiTuChoi()
    {
        var web = _f.MoTrinhDuyet();
        var dai = await DangKyAsync(web, "Khách Dài", "0395770009", new string('a', 100) + "A1");
        Assert.Equal(HttpStatusCode.OK, dai.Status);
        Assert.Contains("tối đa 64", dai.Html);
        foreach (var ten in new[] { "Z", "12345", "!!" })
        {
            var tg = await DangKyAsync(web, ten, "0395770010");
            Assert.Equal(HttpStatusCode.OK, tg.Status);
        }
        Assert.False(await _f.DocCsdlAsync(c => c.TaiKhoans.AnyAsync(t => t.TenDN == "0395770009" || t.TenDN == "0395770010")), "không được tạo tài khoản khi dữ liệu sai");
    }


    private sealed class ApiTatHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw new HttpRequestException("API không phản hồi");
    }

    [Fact]
    public async Task W04_ApiTat_TrangVanMo_BaoHeThongTamThoiKhongPhanHoi_KhongLoi500()
    {
        await using var webApiTat = _f.WebFactory.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.AddHttpClient<WebApiClient>().ConfigurePrimaryHttpMessageHandler(() => new ApiTatHandler())));
        using var client = webApiTat.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var web = new TrinhDuyetWeb(client);

        foreach (var url in new[] { "/", "/Home/Search", "/Account/Login", "/Account/Register" })
            Assert.True((int)(await web.MoAsync(url)).Status < 500, $"{url} bị 5xx khi API tắt");

        var dn = await web.GuiFormAsync("/Account/Login", "/Account/Login", new() { ["TenDangNhap"] = "0395770011", ["MatKhau"] = MatKhau, ["ReturnUrl"] = "" });
        Assert.Equal(HttpStatusCode.OK, dn.Status);
        Assert.Contains("không phản hồi", dn.Html);
    }


    [Fact]
    public async Task W10_HetPhien_ReturnUrlGiuCaQuery()
    {
        var web = _f.MoTrinhDuyet();
        var chuaDangNhap = await web.MoAsync("/Booking/Confirmation?maPhieuDat=BK20260101-0001");
        Assert.Equal(HttpStatusCode.Redirect, chuaDangNhap.Status);
        var dich = Uri.UnescapeDataString(chuaDangNhap.ChuyenHuongToi!);
        Assert.Contains("returnUrl=/Booking/Confirmation?maPhieuDat=BK20260101-0001", dich);

        var http = new DefaultHttpContext();
        http.Request.Method = "GET";
        http.Request.Path = "/Booking/Confirmation";
        http.Request.QueryString = new QueryString("?maPhieuDat=BK20260101-0001");
        var ctx = new ExceptionContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>()) { Exception = new ApiSessionExpiredException() };
        new SessionExpiredFilter().OnException(ctx);
        var chuyen = Assert.IsType<RedirectToActionResult>(ctx.Result);
        Assert.Equal("/Booking/Confirmation?maPhieuDat=BK20260101-0001", chuyen.RouteValues!["returnUrl"]);

        http.Request.Method = "POST";
        var ctxPost = new ExceptionContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>()) { Exception = new ApiSessionExpiredException() };
        new SessionExpiredFilter().OnException(ctxPost);
        Assert.Null(Assert.IsType<RedirectToActionResult>(ctxPost.Result).RouteValues!["returnUrl"]);
    }

    [Fact]
    public async Task W11_W12_TimPhong_NgayQuaKhuBaoDungNguyenNhan_VaLocSoKhachTheoSucChuaToiDa()
    {
        var (_, tenLoai) = await TaoLoaiAsync("WRT W12", "6931");
        var web = _f.MoTrinhDuyet();

        var quaKhu = await web.MoAsync("/Home/Search?ngayNhan=2020-01-01&ngayTra=2020-01-03&soKhach=2");
        Assert.Equal(HttpStatusCode.OK, quaKhu.Status);
        Assert.Contains("quá khứ", quaKhu.Html);
        Assert.DoesNotContain("chưa tải được danh sách", quaKhu.Html);

        var nhan = HomNay.AddDays(90);
        string Tim(int khach) => $"/Home/Search?ngayNhan={Ngay(nhan)}&ngayTra={Ngay(nhan.AddDays(1))}&soKhach={khach}";
        Assert.Contains(tenLoai, (await web.MoAsync(Tim(3))).Html);
        Assert.DoesNotContain(tenLoai, (await web.MoAsync(Tim(4))).Html);
    }


    [Fact]
    public async Task W13_HeaderBaoMat_CoTrenMoiPhanHoi()
    {
        using var client = _f.WebFactory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        foreach (var url in new[] { "/", "/Account/Login", "/khong-co-trang-nay" })
        {
            using var res = await client.GetAsync(url);
            Assert.True(res.Headers.Contains("Content-Security-Policy"), $"{url} thiếu CSP");
            Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").Single());
            Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.True(res.Headers.Contains("Referrer-Policy"), $"{url} thiếu Referrer-Policy");
            Assert.Contains("frame-ancestors 'none'", res.Headers.GetValues("Content-Security-Policy").Single());
            Assert.False(res.Headers.Contains("Server"), $"{url} lộ header Server");
        }
    }

    [Fact]
    public async Task W17_TrangLoi404_ThanThienTiengViet_CoMenu()
    {
        var web = _f.MoTrinhDuyet();
        var tg = await web.MoAsync("/abc-khong-ton-tai");
        Assert.Equal(HttpStatusCode.NotFound, tg.Status);
        Assert.False(string.IsNullOrWhiteSpace(tg.Html));
        Assert.Contains("Không tìm thấy", tg.Html);
        Assert.Contains("Đăng nhập", tg.Html);
    }

    [Fact]
    public async Task W19_W20_W21_DatPhong_GoiYTruyCapVaBuocHoanTat_ChiTietBoCucXemORiengBangTrinhDuyet()
    {
        var web = await KhachMoiAsync("0395770012");
        var book = await web.MoAsync("/Booking/BookGroup");
        Assert.Contains("aria-label", book.Html);
        Assert.Contains("dd/mm/yyyy", book.Html);
        Assert.Contains(":hidden:not(.flatpickr-input)", book.Html);

        var about = await web.MoAsync("/Home/About");
        Assert.DoesNotContain(" g-5", about.Html.Replace("g-lg-5", ""));
    }


    [Fact]
    public async Task W15_DatNamXa_BiChan()
    {
        var (maLoai, _) = await TaoLoaiAsync("WRT W15", "6941");
        var web = await KhachMoiAsync("0395770013");
        var tg = await web.GuiFormAsync($"/Booking/Book?maLoai={maLoai}", "/Booking/Book", new()
            { ["MaLoai"] = maLoai, ["NgayNhan"] = "9999-12-30", ["NgayTra"] = "9999-12-31", ["SoKhach"] = "1" });
        Assert.Equal(HttpStatusCode.OK, tg.Status);
        Assert.Equal(0, await DemPhieuAsync("0395770013"));
    }

    [Fact]
    public async Task W16_HuyDonChuaDatCoc_ThongBaoKhongNoiHoanCocSai()
    {
        var (maLoai, _) = await TaoLoaiAsync("WRT W16", "6951");
        var web = await KhachMoiAsync("0395770014");
        var nhan = HomNay.AddDays(95);
        var dat = await web.GuiFormAsync($"/Booking/Book?maLoai={maLoai}", "/Booking/Book", new()
            { ["MaLoai"] = maLoai, ["NgayNhan"] = Ngay(nhan), ["NgayTra"] = Ngay(nhan.AddDays(1)), ["SoKhach"] = "1" });
        var ma = MaPhieuTuUrl(dat.ChuyenHuongToi!);

        var huy = await web.GuiFormAsync($"/Booking/Detail?maPhieuDat={ma}", "/Booking/Cancel", new() { ["maPhieuDat"] = ma });
        Assert.Equal(HttpStatusCode.Redirect, huy.Status);
        var sau = await web.TheoChuyenHuongAsync(huy);
        Assert.Contains("chưa thanh toán tiền cọc nên không có khoản nào cần hoàn", sau.Html);
        Assert.DoesNotContain("không được hoàn cọc", sau.Html);
    }


    [Fact]
    public async Task W18_TrangThanhToan_KhongLoTenCauHinh_VaKhiDemoModeTatThiKhongCoNutGiaLap()
    {
        var (maLoai, _) = await TaoLoaiAsync("WRT W18", "6961");
        var web = await KhachMoiAsync("0395770015");
        var nhan = HomNay.AddDays(97);
        var dat = await web.GuiFormAsync($"/Booking/Book?maLoai={maLoai}", "/Booking/Book", new()
            { ["MaLoai"] = maLoai, ["NgayNhan"] = Ngay(nhan), ["NgayTra"] = Ngay(nhan.AddDays(1)), ["SoKhach"] = "1" });
        var ma = MaPhieuTuUrl(dat.ChuyenHuongToi!);

        var bat = await web.GuiFormAsync($"/Booking/Confirmation?maPhieuDat={ma}", "/Payment/Start", new() { ["maPhieuDat"] = ma });
        Assert.Contains("/Payment/Transfer", bat.ChuyenHuongToi);
        var trang = await web.TheoChuyenHuongAsync(bat);
        Assert.Equal(HttpStatusCode.OK, trang.Status);
        Assert.DoesNotContain("Payment:", trang.Html);
        Assert.DoesNotContain("Chế độ thử nghiệm", trang.Html);
        Assert.DoesNotContain("SimulatePaid", trang.Html);

        var gd1 = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => web.GuiFormAsync($"/Booking/Confirmation?maPhieuDat={ma}", "/Payment/Start", new() { ["maPhieuDat"] = ma })));
        Assert.Single(gd1.Select(x => x.ChuyenHuongToi).Distinct());
        Assert.Equal(1, await _f.DocCsdlAsync(c => c.GiaoDichChuyenKhoans.CountAsync(g => g.MaThamChieu == ma)));
    }
}
