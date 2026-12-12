using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Guests;
using HotelNoSQL.Api.Services.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class PasswordResetFlowTests : SystemTestBase
{
    private const string MatKhauCu = "MatKhauCu@2026";
    private const string MatKhauMoi = "MatKhauMoi@2026";
    private const string TieuDeMa = "Mã xác nhận";

    public PasswordResetFlowTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private CapturingEmailSender Thu => Fixture.Emails;

    private async Task<(string SoDT, string Email, string MaKhach)> DangKyAsync(string soDT, string? email = null, bool xacMinh = true)
    {
        email ??= $"khach{soDT}@reset.test";
        var kq = await DocDataAsync<RegisterResultDto>(await Client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest { HoTen = "Nguyễn Văn Quên", SoDT = soDT, Email = email, MatKhau = MatKhauCu }), HttpStatusCode.Created);
        if (xacMinh)
            await XacMinhEmailAsync(email.Trim());
        return (soDT, email, kq.MaKhach);
    }

    private Task XacMinhEmailAsync(string email) => Task.CompletedTask;

    private Task<HttpResponseMessage> QuenMatKhauAsync(string email, HttpClient? client = null)
        => (client ?? Client).PostAsJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest { Email = email });

    private static string LayMa(EmailMessage thu)
    {
        var m = Regex.Match(thu.TextBody, @"Mã xác nhận của bạn là: (\d{6})");
        Assert.True(m.Success, "Email phải chứa mã xác nhận 6 số: " + thu.TextBody);
        return m.Groups[1].Value;
    }

    private async Task<string> YeuCauVaLayMaAsync(string email, int boQuaDauTien = 0)
    {
        Assert.Equal(HttpStatusCode.OK, (await QuenMatKhauAsync(email)).StatusCode);
        var thu = await Thu.ChoThuAsync(email, TieuDeMa, boQuaDauTien: boQuaDauTien);
        Assert.NotNull(thu);
        return LayMa(thu!);
    }

    private Task<HttpResponseMessage> XacNhanMaAsync(string email, string ma)
        => Client.PostAsJsonAsync("/api/v1/auth/forgot-password/verify", new VerifyResetCodeRequest { Email = email, Ma = ma });

    private async Task<string> YeuCauVaLayTokenAsync(string email, int boQuaDauTien = 0)
    {
        var ma = await YeuCauVaLayMaAsync(email, boQuaDauTien);
        return (await DocDataAsync<VerifyResetCodeResultDto>(await XacNhanMaAsync(email, ma), HttpStatusCode.OK)).Token;
    }

    private static string MaSai(string maDung) => maDung == "000000" ? "000001" : "000000";

    private Task<HttpResponseMessage> DatLaiAsync(string token, string matKhauMoi = MatKhauMoi)
        => Client.PostAsJsonAsync("/api/v1/auth/reset-password", new ResetPasswordRequest { Token = token, MatKhauMoi = matKhauMoi });

    private Task<HttpResponseMessage> DangNhapRawAsync(string tenDangNhap, string matKhau)
        => Client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest { TenDangNhap = tenDangNhap, MatKhau = matKhau });


    [Fact]
    public async Task LuongDayDu_DangKy_QuenMatKhau_NhapMa_DatLai_DangNhap()
    {
        var (soDT, email, _) = await DangKyAsync("0399000001");

        var raw = await (await QuenMatKhauAsync("  KHACH0399000001@Reset.TEST  ")).Content.ReadAsStringAsync();
        Assert.Contains("mã xác nhận", raw);
        Assert.DoesNotContain("lienKet", raw, StringComparison.OrdinalIgnoreCase);

        var thu = await Thu.ChoThuAsync(email, TieuDeMa);
        Assert.NotNull(thu);
        Assert.Contains("Nguyễn Văn Quên", thu!.TextBody);
        Assert.Contains("10 phút", thu.TextBody);
        Assert.DoesNotContain("http", thu.TextBody);
        Assert.DoesNotContain("<a ", thu.HtmlBody);
        var ma = LayMa(thu);
        Assert.Contains(ma, thu.HtmlBody);

        var luuTru = await DocCsdlAsync(db => db.YeuCauDatLaiMatKhaus.Where(x => x.TenDN == soDT).Select(x => x.MaXacNhanHash).ToListAsync());
        Assert.Single(luuTru);
        Assert.DoesNotContain(ma, luuTru[0]);

        var token = (await DocDataAsync<VerifyResetCodeResultDto>(await XacNhanMaAsync(email, ma), HttpStatusCode.OK)).Token;
        Assert.True(token.Length >= 43);
        Assert.Equal(HttpStatusCode.OK, (await DatLaiAsync(token)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await DangNhapRawAsync(soDT, MatKhauCu)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await DangNhapRawAsync(soDT, MatKhauMoi)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await DangNhapRawAsync(email, MatKhauMoi)).StatusCode);

        await DocLoiAsync(await XacNhanMaAsync(email, ma), HttpStatusCode.BadRequest, "MA_XAC_NHAN_HET_HAN");
        await DocLoiAsync(await DatLaiAsync(token, "MatKhauKhac@2026"), HttpStatusCode.BadRequest, "PHIEN_DAT_LAI_KHONG_HOP_LE");
        Assert.Equal(HttpStatusCode.OK, (await DangNhapRawAsync(soDT, MatKhauMoi)).StatusCode);

        Assert.NotNull(await Thu.ChoThuAsync(email, "đã được thay đổi"));
    }

    [Fact]
    public async Task EmailChuaDangKy_Tra404_VaKhongGuiThu()
    {
        const string chuaCo = "khong.ton.tai.0399@reset.test";

        await DocLoiAsync(await QuenMatKhauAsync(chuaCo), HttpStatusCode.NotFound, "EMAIL_CHUA_DANG_KY");
        await DocLoiAsync(await XacNhanMaAsync(chuaCo, "123456"), HttpStatusCode.NotFound, "EMAIL_CHUA_DANG_KY");

        await Task.Delay(500);
        Assert.Equal(0, Thu.Dem(chuaCo));
    }

    [Theory]
    [InlineData("0399000099")]
    [InlineData("khong-phai-email")]
    [InlineData("a@b")]
    public async Task DauVaoKhongPhaiEmail_Tra400(string dauVao)
    {
        await DocLoiAsync(await QuenMatKhauAsync(dauVao), HttpStatusCode.BadRequest, "EMAIL_KHONG_HOP_LE");
        await DocLoiAsync(await XacNhanMaAsync(dauVao, "123456"), HttpStatusCode.BadRequest, "EMAIL_KHONG_HOP_LE");
    }

    [Fact]
    public async Task ThieuEmail_Tra400()
    {
        await DocLoiAsync(await QuenMatKhauAsync("   "), HttpStatusCode.BadRequest, "THIEU_THONG_TIN");
        var r = await Client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var r2 = await Client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { dinhDanh = "0399000001" });
        Assert.Equal(HttpStatusCode.BadRequest, r2.StatusCode);
    }

    [Fact]
    public async Task NhapSaiMa_BaoSaiVaSoLanConLai_NhapDungSauDoVanDuocDung()
    {
        var (_, email, _) = await DangKyAsync("0399000015");
        var ma = await YeuCauVaLayMaAsync(email);

        var loi = await DocLoiAsync(await XacNhanMaAsync(email, MaSai(ma)), HttpStatusCode.BadRequest, "MA_XAC_NHAN_SAI");
        Assert.Contains("không đúng", loi.Error.Message);
        Assert.Contains("còn 4 lần", loi.Error.Message);
        var loi2 = await DocLoiAsync(await XacNhanMaAsync(email, MaSai(ma)), HttpStatusCode.BadRequest, "MA_XAC_NHAN_SAI");
        Assert.Contains("còn 3 lần", loi2.Error.Message);

        await DocLoiAsync(await XacNhanMaAsync(email, "  "), HttpStatusCode.BadRequest, "THIEU_MA_XAC_NHAN");
        await DocLoiAsync(await XacNhanMaAsync(email, "abc"), HttpStatusCode.BadRequest, "MA_XAC_NHAN_SAI");

        Assert.Equal(HttpStatusCode.OK, (await XacNhanMaAsync(email, " " + ma + " ")).StatusCode);
    }

    [Fact]
    public async Task NhapSaiQuaSoLan_YeuCauHetHieuLuc_PhaiXinMaMoi()
    {
        var (_, email, _) = await DangKyAsync("0399000016");
        var ma = await YeuCauVaLayMaAsync(email);

        for (var i = 1; i <= 4; i++)
            await DocLoiAsync(await XacNhanMaAsync(email, MaSai(ma)), HttpStatusCode.BadRequest, "MA_XAC_NHAN_SAI");
        var cuoi = await DocLoiAsync(await XacNhanMaAsync(email, MaSai(ma)), HttpStatusCode.BadRequest, "MA_XAC_NHAN_SAI");
        Assert.Contains("hết lượt", cuoi.Error.Message);

        await DocLoiAsync(await XacNhanMaAsync(email, ma), HttpStatusCode.BadRequest, "MA_XAC_NHAN_HET_LUOT");
        await DocLoiAsync(await XacNhanMaAsync(email, ma), HttpStatusCode.BadRequest, "MA_XAC_NHAN_HET_HAN");

        var maMoi = await YeuCauVaLayMaAsync(email, boQuaDauTien: 1);
        Assert.Equal(HttpStatusCode.OK, (await XacNhanMaAsync(email, maMoi)).StatusCode);
    }

    [Fact]
    public async Task MaHetHan_KhongDungDuoc_MatKhauVanNguyen()
    {
        var (soDT, email, _) = await DangKyAsync("0399000006");
        var ma = await YeuCauVaLayMaAsync(email);

        await DocCsdlAsync(db => db.YeuCauDatLaiMatKhaus.Where(x => x.TenDN == soDT)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.HanDung, DateTime.Now.AddMinutes(-1))));

        await DocLoiAsync(await XacNhanMaAsync(email, ma), HttpStatusCode.BadRequest, "MA_XAC_NHAN_HET_HAN");
        Assert.Equal(HttpStatusCode.OK, (await DangNhapRawAsync(soDT, MatKhauCu)).StatusCode);
    }

    [Fact]
    public async Task ChuaYeuCauMa_NhapMa_BaoHetHan()
    {
        var (_, email, _) = await DangKyAsync("0399000017");

        await DocLoiAsync(await XacNhanMaAsync(email, "123456"), HttpStatusCode.BadRequest, "MA_XAC_NHAN_HET_HAN");
    }

    [Fact]
    public async Task YeuCauMoi_LamMaCuMatHieuLuc()
    {
        var (_, email, _) = await DangKyAsync("0399000003");
        var ma1 = await YeuCauVaLayMaAsync(email);
        var ma2 = await YeuCauVaLayMaAsync(email, boQuaDauTien: 1);
        if (ma1 == ma2)
            return;

        await DocLoiAsync(await XacNhanMaAsync(email, ma1), HttpStatusCode.BadRequest, "MA_XAC_NHAN_SAI");
        Assert.Equal(HttpStatusCode.OK, (await XacNhanMaAsync(email, ma2)).StatusCode);
    }

    [Fact]
    public async Task GioiHanTheoTaiKhoan_NamYeuCauMoiGio_YeuCauThuSauBiTuChoi()
    {
        var (_, email, _) = await DangKyAsync("0399000004");
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.OK, (await QuenMatKhauAsync(email)).StatusCode);

        await DocLoiAsync(await QuenMatKhauAsync(email), (HttpStatusCode)429, "QUA_NHIEU_YEU_CAU");

        Assert.NotNull(await Thu.ChoThuAsync(email, TieuDeMa, boQuaDauTien: 4));
        await Task.Delay(600);
        Assert.Equal(5, Thu.Dem(email, TieuDeMa));
    }

    [Fact]
    public async Task DatLaiThanhCong_MoKhoaTaiKhoan_VaThuHoiPhienCu()
    {
        var (soDT, email, _) = await DangKyAsync("0399000005");
        var phienCu = await DocDataAsync<LoginResultDto>(await DangNhapRawAsync(soDT, MatKhauCu), HttpStatusCode.OK);

        for (var i = 0; i < 5; i++)
            await DangNhapRawAsync(soDT, "sai-mat-khau");
        Assert.Equal((HttpStatusCode)423, (await DangNhapRawAsync(soDT, MatKhauCu)).StatusCode);

        var token = await YeuCauVaLayTokenAsync(email);
        Assert.Equal(HttpStatusCode.OK, (await DatLaiAsync(token)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await DangNhapRawAsync(soDT, MatKhauMoi)).StatusCode);
        var lamMoi = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = phienCu.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, lamMoi.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("khong-phai-ma")]
    public async Task MaDatLaiGiaKhongHopLe_Tra400(string token)
        => await DocLoiAsync(await DatLaiAsync(string.IsNullOrEmpty(token) ? " " : token), HttpStatusCode.BadRequest, "PHIEN_DAT_LAI_KHONG_HOP_LE");

    [Fact]
    public async Task MaXacNhanChuaNhapDung_KhongDoiDuocMatKhau()
    {
        var (soDT, email, _) = await DangKyAsync("0399000018");
        var ma = await YeuCauVaLayMaAsync(email);

        await DocLoiAsync(await DatLaiAsync(ma), HttpStatusCode.BadRequest, "PHIEN_DAT_LAI_KHONG_HOP_LE");
        Assert.Equal(HttpStatusCode.OK, (await DangNhapRawAsync(soDT, MatKhauCu)).StatusCode);
    }

    [Fact]
    public async Task MatKhauMoiQuaNgan_KhongLamMatMaDatLai()
    {
        var (_, email, _) = await DangKyAsync("0399000007");
        var token = await YeuCauVaLayTokenAsync(email);

        await DocLoiAsync(await DatLaiAsync(token, "ngan"), HttpStatusCode.BadRequest, "MAT_KHAU_QUA_NGAN");
        Assert.Equal(HttpStatusCode.OK, (await DatLaiAsync(token)).StatusCode);
    }

    [Fact]
    public async Task DangKy_BatBuocEmailHopLe()
    {
        await DocLoiAsync(await Client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest { HoTen = "Không email", SoDT = "0399000008", MatKhau = MatKhauCu }), HttpStatusCode.BadRequest, "THIEU_EMAIL");
        await DocLoiAsync(await Client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest { HoTen = "Email sai", SoDT = "0399000008", Email = "khong-hop-le", MatKhau = MatKhauCu }), HttpStatusCode.BadRequest, "EMAIL_KHONG_HOP_LE");

        var (_, email, _) = await DangKyAsync("0399000009", "  co.khoang.trang.0399@reset.test  ");
        Assert.Equal(HttpStatusCode.OK, (await QuenMatKhauAsync("co.khoang.trang.0399@reset.test")).StatusCode);
        Assert.NotNull(await Thu.ChoThuAsync("co.khoang.trang.0399@reset.test", TieuDeMa));
        Assert.Equal("co.khoang.trang.0399@reset.test", email.Trim());
    }

    [Fact]
    public async Task ChuaCauHinhEmail_Tra503_KhongGiaVoDaGui()
    {
        var (_, email, _) = await DangKyAsync("0399000010");
        Thu.IsConfigured = false;
        try
        {
            await DocLoiAsync(await QuenMatKhauAsync(email), HttpStatusCode.ServiceUnavailable, "EMAIL_CHUA_KHA_DUNG");
            await DocLoiAsync(await QuenMatKhauAsync("khong-phai-email"), HttpStatusCode.BadRequest, "EMAIL_KHONG_HOP_LE");
            var daTao = await DocCsdlAsync(db => db.YeuCauDatLaiMatKhaus.CountAsync(x => x.TenDN == "0399000010"));
            Assert.Equal(0, daTao);
        }
        finally
        {
            Thu.IsConfigured = true;
        }
    }

    [Fact]
    public async Task GuiEmailLoiTamThoi_TuThuLaiVaVanDenNoi()
    {
        var (_, email, _) = await DangKyAsync("0399000011");
        await Task.Delay(600);
        var truoc = Thu.SoLanGoi;
        Thu.SoLanLoiTamThoi = 2;

        Assert.Equal(HttpStatusCode.OK, (await QuenMatKhauAsync(email)).StatusCode);
        Assert.NotNull(await Thu.ChoThuAsync(email, TieuDeMa));
        Assert.Equal(3, Thu.SoLanGoi - truoc);
    }

    [Fact]
    public async Task GioiHanTheoIp_VuotQuaTra429_MoiIpMotBoDem()
    {
        var (_, email, _) = await DangKyAsync("0399000012");

        using var factory = Fixture.Factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:ForgotPasswordMaxPerIp"] = "2",
            ["Auth:ForgotPasswordWindowMinutes"] = "15"
        })));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        Assert.Equal(HttpStatusCode.OK, (await QuenMatKhauAsync(email, client)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await QuenMatKhauAsync(email, client)).StatusCode);

        var bi429 = await QuenMatKhauAsync(email, client);
        await DocLoiAsync(bi429, (HttpStatusCode)429, "QUA_NHIEU_YEU_CAU");
        Assert.True(bi429.Headers.Contains("Retry-After"));

        using var reqNguoiKhac = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/forgot-password") { Content = JsonContent.Create(new ForgotPasswordRequest { Email = email }) };
        reqNguoiKhac.Headers.Add("X-Forwarded-For", "203.0.113.77");
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(reqNguoiKhac)).StatusCode);
        Assert.Equal((HttpStatusCode)429, (await QuenMatKhauAsync(email, client)).StatusCode);
    }

    [Fact]
    public async Task DoiEmail_BaoChoEmailCu_KhachTuDoiVaLeTanDoi()
    {
        var (soDT, emailCu, maKhach) = await DangKyAsync("0399000013");
        var auth = await DangNhapAsync(soDT, MatKhauCu);
        var authLeTan = await DangNhapAsync("letan");

        var emailMoi = "moi.0399000013@reset.test";
        Assert.Equal(HttpStatusCode.OK, (await GuiAsync(HttpMethod.Put, "/api/v1/users/me", auth,
            new UpdateProfileRequest { HoTen = "Nguyễn Văn Quên", SoDT = soDT, Email = emailMoi })).StatusCode);
        var baoCu = await Thu.ChoThuAsync(emailCu, "Email tài khoản");
        Assert.NotNull(baoCu);
        Assert.DoesNotContain(emailMoi, baoCu!.TextBody);
        Assert.Equal(0, Thu.Dem(emailMoi, "Email tài khoản"));

        await DocLoiAsync(await QuenMatKhauAsync(emailCu), HttpStatusCode.NotFound, "EMAIL_CHUA_DANG_KY");
        await Task.Delay(400);
        Assert.Equal(0, Thu.Dem(emailCu, TieuDeMa));
        await XacMinhEmailAsync(emailMoi);
        Assert.NotNull(await YeuCauVaLayTokenAsync(emailMoi));

        var (_, emailKhac, _) = await DangKyAsync("0399000014");
        var body = new GuestRequest { HoTen = "Nguyễn Văn Quên", SoDT = soDT, Email = emailKhac };
        await DocLoiAsync(await GuiAsync(HttpMethod.Put, $"/api/v1/guests/{maKhach}", authLeTan, body), HttpStatusCode.Conflict, "EMAIL_DA_TON_TAI");

        body.Email = "letan.doi.0399000013@reset.test";
        Assert.Equal(HttpStatusCode.OK, (await GuiAsync(HttpMethod.Put, $"/api/v1/guests/{maKhach}", authLeTan, body)).StatusCode);
        Assert.NotNull(await Thu.ChoThuAsync(emailMoi, "Email tài khoản"));
    }

    [Fact]
    public async Task DoiEmail_MaXacNhanDaGuiChoEmailCuMatHieuLuc()
    {
        var (soDT, emailCu, _) = await DangKyAsync("0399000019");
        var ma = await YeuCauVaLayMaAsync(emailCu);
        var auth = await DangNhapAsync(soDT, MatKhauCu);

        Assert.Equal(HttpStatusCode.OK, (await GuiAsync(HttpMethod.Put, "/api/v1/users/me", auth,
            new UpdateProfileRequest { HoTen = "Nguyễn Văn Quên", SoDT = soDT, Email = "moi.0399000019@reset.test" })).StatusCode);

        await DocLoiAsync(await XacNhanMaAsync("moi.0399000019@reset.test", ma), HttpStatusCode.BadRequest, "MA_XAC_NHAN_HET_HAN");
    }

    [Fact]
    public async Task TaiKhoanNhanVien_KhongQuenMatKhauQuaEmail()
    {
        await DocLoiAsync(await QuenMatKhauAsync("letan@reset.test"), HttpStatusCode.NotFound, "EMAIL_CHUA_DANG_KY");
        await Task.Delay(400);
        Assert.Equal(0, Thu.Dem("letan@reset.test"));
    }
}
