using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Payments;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Api.Services.Payments;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

public abstract class AccountantTestBase : ManagerTestBase
{
    protected const string BiMatWebhook = "dev-only-hotelnosql-bank-webhook-secret-change-me";
    protected const string TaiKhoanNganHang = "0123456789";

    protected AccountantTestBase(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    protected static string Ngay(DateOnly d) => d.ToString("yyyy-MM-dd");

    protected static string DauThang => Ngay(new DateOnly(HomNay.Year, HomNay.Month, 1));

    protected async Task<(string MaPhieuNhan, string MaHD, InvoiceDto HoaDon)> TaoHoaDonAsync(string maPhong, string soDT, int soNguoi = 1, params (string MaDV, int SoLuong)[] dichVus)
    {
        var maKhach = await TaoKhachAsync(AuthLeTan, soDT);
        var nhan = await NhanPhongWalkInAsync(AuthLeTan, maKhach, maPhong, soNguoi);
        foreach (var (maDV, soLuong) in dichVus)
            await DocDataAsync<StayServiceUsageDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/stays/{nhan.MaPhieuNhan}/{maPhong}/services", AuthLeTan,
                new AddStayServiceRequest { MaDV = maDV, SoLuong = soLuong }), HttpStatusCode.Created);
        var tra = await DocDataAsync<CheckOutResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/stays/{nhan.MaPhieuNhan}/{maPhong}/check-out", AuthLeTan, new { }), HttpStatusCode.OK);
        var hoaDon = await LayAsync<InvoiceDto>($"/api/v1/invoices/{tra.MaHoaDon}", AuthKeToan);
        return (nhan.MaPhieuNhan, tra.MaHoaDon!, hoaDon);
    }

    protected async Task<string> NhanVaTraPhongTheoPhieuAsync(string maPhieuDat, string maPhong)
    {
        var nhan = await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{maPhieuDat}/check-in", AuthLeTan, YeuCauNhanPhong(1, maPhong)), HttpStatusCode.Created);
        var tra = await DocDataAsync<CheckOutResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/stays/{nhan.MaPhieuNhan}/{maPhong}/check-out", AuthLeTan, new { }), HttpStatusCode.OK);
        return tra.MaHoaDon!;
    }

    protected async Task<BookingDto> TaoPhieuCocAsync(string maKhach, string maLoai, int soNgayToiNgayDon, bool xacNhanCoc)
    {
        var phieu = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(soNgayToiNgayDon), HomNay.AddDays(soNgayToiNgayDon + 1));
        return xacNhanCoc ? await XacNhanCocAsync(AuthLeTan, phieu.MaPhieuDat) : phieu;
    }

    protected async Task<CancelBookingResultDto> HuyPhieuAsync(string maPhieuDat, string lyDo = "Khách đổi kế hoạch")
        => await DocDataAsync<CancelBookingResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{maPhieuDat}/cancel", AuthLeTan, new CancelBookingRequest { LyDo = lyDo }), HttpStatusCode.OK);


    protected async Task<TransferDto> TaoMaQrAsync(AuthenticationHeaderValue auth, string loai, string maThamChieu, decimal? soTien = null)
        => await DocDataAsync<TransferDto>(await GuiAsync(HttpMethod.Post, "/api/v1/payments/transfers", auth,
            new CreateTransferRequest { LoaiThamChieu = loai, MaThamChieu = maThamChieu, SoTien = soTien }), HttpStatusCode.Created);

    protected async Task<BankNotificationResultDto> GuiThongBaoNganHangAsync(string maNganHang, decimal soTien, string noiDung, string? soTaiKhoan = null, DateTime? thoiGian = null)
    {
        var tb = new BankNotificationRequest
        {
            MaGiaoDichNganHang = maNganHang, SoTaiKhoanNhan = soTaiKhoan ?? TaiKhoanNganHang, SoTien = soTien, NoiDung = noiDung, ThoiGian = thoiGian ?? DateTime.Now
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/webhooks/bank") { Content = JsonContent.Create(tb) };
        request.Headers.Add("X-Signature", WebhookSignature.Sign(BiMatWebhook, tb));
        return await DocDataAsync<BankNotificationResultDto>(await Client.SendAsync(request), HttpStatusCode.OK);
    }

    protected static string MaNganHangMoi(string tienTo = "KTNH") => tienTo + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
}
