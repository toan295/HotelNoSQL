using System.Net.Sockets;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Api.Services.Auth;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.Tests.Services;

public class EmailTests
{
    [Theory]
    [InlineData("a@b.vn", "a@b.vn")]
    [InlineData("  Nguyen.Van@Example.COM  ", "Nguyen.Van@Example.COM")]
    public void ChuanHoaEmail_HopLe_CatKhoangTrang(string vao, string ra)
        => Assert.Equal(ra, PasswordService.ChuanHoaEmail(vao));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ChuanHoaEmail_Rong_Tra400ThieuThongTin(string? vao)
    {
        var ex = Assert.Throws<ApiException>(() => PasswordService.ChuanHoaEmail(vao));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("THIEU_THONG_TIN", ex.Code);
    }

    [Theory]
    [InlineData("0912345678")]
    [InlineData("khong-phai-email")]
    [InlineData("a@b")]
    [InlineData("a b@c.vn")]
    public void ChuanHoaEmail_SaiDinhDang_Tra400EmailKhongHopLe(string vao)
    {
        var ex = Assert.Throws<ApiException>(() => PasswordService.ChuanHoaEmail(vao));
        Assert.Equal("EMAIL_KHONG_HOP_LE", ex.Code);
    }

    [Fact]
    public void MauEmail_MaXacNhan_CoMaVaThoiHanOCaHaiBan_VaMaHoaHtmlTenNguoiDung()
    {
        var thu = MauEmail.MaXacNhan("nguoi@example.com", "<script>alert(1)</script> & Co", "012345", 10, new DateTime(2026, 9, 27, 8, 5, 0));

        Assert.Equal("nguoi@example.com", thu.To);
        Assert.Contains("012345", thu.TextBody);
        Assert.Contains("012345", thu.HtmlBody);
        Assert.Contains("10 phút", thu.TextBody);
        Assert.Contains("08:05 ngày 27/09/2026", thu.TextBody);
        Assert.DoesNotContain("http", thu.TextBody);
        Assert.DoesNotContain("<a ", thu.HtmlBody);
        Assert.DoesNotContain("<script>", thu.HtmlBody);
        Assert.Contains("&lt;script&gt;", thu.HtmlBody);
        Assert.False(string.IsNullOrWhiteSpace(thu.Subject));
    }

    [Fact]
    public void TaoMaXacNhan_LaSauChuSo_VaBamMaGanVoiTaiKhoan()
    {
        for (var i = 0; i < 200; i++)
            Assert.Matches(@"^\d{6}$", PasswordService.TaoMaXacNhan());

        Assert.NotEqual(PasswordService.BamMaXacNhan("0912345678", "123456"), PasswordService.BamMaXacNhan("0987654321", "123456"));
        Assert.Equal(PasswordService.BamMaXacNhan("0912345678", "123456"), PasswordService.BamMaXacNhan("0912345678", "123456"));
        Assert.DoesNotContain("123456", PasswordService.BamMaXacNhan("0912345678", "123456"));
    }

    [Fact]
    public void MauEmail_DaDoiEmail_KhongLoEmailMoiNguyenVan()
    {
        var thu = MauEmail.DaDoiEmail("cu@example.com", "An", "nguyen.van.moi@example.com", DateTime.Now);

        Assert.DoesNotContain("nguyen.van.moi@example.com", thu.TextBody);
        Assert.DoesNotContain("nguyen.van.moi@example.com", thu.HtmlBody);
        Assert.Contains("@example.com", thu.TextBody);
    }

    [Fact]
    public void LaLoiTamThoi_PhanLoaiDung()
    {
        Assert.True(EmailDispatcher.LaLoiTamThoi(new IOException("mạng")));
        Assert.True(EmailDispatcher.LaLoiTamThoi(new SocketException()));
        Assert.True(EmailDispatcher.LaLoiTamThoi(new TimeoutException()));
        Assert.True(EmailDispatcher.LaLoiTamThoi(new SmtpProtocolException("giao thức")));
        Assert.False(EmailDispatcher.LaLoiTamThoi(new MailKit.Security.AuthenticationException("sai mật khẩu")));
        Assert.False(EmailDispatcher.LaLoiTamThoi(new InvalidOperationException("chưa cấu hình")));
    }

    [Theory]
    [InlineData("smtp.gmail.com", "no-reply@hotelnosql.vn", true)]
    [InlineData("", "no-reply@hotelnosql.vn", false)]
    [InlineData("smtp.gmail.com", "", false)]
    [InlineData("smtp.gmail.com", "khong-phai-email", false)]
    [InlineData(null, null, false)]
    public void SmtpEmailSender_IsConfigured_ChiKhiCoHostVaFromHopLe(string? host, string? from, bool mongDoi)
    {
        var options = Options.Create(new EmailOptions { Smtp = new SmtpOptions { Host = host, From = from } });
        var sender = new SmtpEmailSender(options, NullLogger<SmtpEmailSender>.Instance);

        Assert.Equal(mongDoi, sender.IsConfigured);
    }

    [Fact]
    public async Task SmtpEmailSender_ChuaCauHinh_NemLoiThayVaGiaVoDaGui()
    {
        var sender = new SmtpEmailSender(Options.Create(new EmailOptions()), NullLogger<SmtpEmailSender>.Instance);

        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(new EmailMessage("a@b.vn", null, "x", "<b>x</b>", "x")));
    }

    [Fact]
    public void ChannelEmailQueue_IsAvailable_TheoCauHinhCuaBoGui()
    {
        var chuaCauHinh = new ChannelEmailQueue(new SmtpEmailSender(Options.Create(new EmailOptions()), NullLogger<SmtpEmailSender>.Instance), NullLogger<ChannelEmailQueue>.Instance);
        Assert.False(chuaCauHinh.IsAvailable);

        var daCauHinh = new ChannelEmailQueue(new SmtpEmailSender(
            Options.Create(new EmailOptions { Smtp = new SmtpOptions { Host = "h", From = "a@b.vn" } }), NullLogger<SmtpEmailSender>.Instance), NullLogger<ChannelEmailQueue>.Instance);
        Assert.True(daCauHinh.IsAvailable);
        Assert.True(daCauHinh.TryEnqueue(new EmailMessage("a@b.vn", null, "x", "x", "x")));
    }
}
