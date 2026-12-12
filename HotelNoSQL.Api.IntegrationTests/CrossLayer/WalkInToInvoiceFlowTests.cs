using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Guests;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Stays;

namespace HotelNoSQL.Api.IntegrationTests.CrossLayer;

[Collection(IntegrationTestCollection.Name)]
public class WalkInToInvoiceFlowTests
{
    private readonly HttpClient _client;

    public WalkInToInvoiceFlowTests(IntegrationTestFixture fixture)
    {
        _client = fixture.Client;
    }

    [Fact]
    public async Task LuongDayDu_TaoKhach_NhanPhongWalkIn_DungDichVu_TraPhong_XemHoaDon_DiDungTungBuoc()
    {
        var loginResponse = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            TenDangNhap = "letan",
            MatKhau = "Demo@123"
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var loginBody = await loginResponse.Content.ReadFromJsonAsync<ApiResponse<LoginResultDto>>();
        var accessToken = loginBody!.Data!.AccessToken;

        var authHeader = new AuthenticationHeaderValue("Bearer", accessToken);

        var soDTDuyNhat = $"09{DateTime.Now:HHmmssff}";
        using var guestRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/guests")
        {
            Content = JsonContent.Create(new GuestRequest
            {
                HoTen = "Nguyen Van Khach Vang Lai (Khoi 7 dot 2)",
                SoDT = soDTDuyNhat,
                CCCD = "079099001234"
            })
        };
        guestRequest.Headers.Authorization = authHeader;
        var guestResponse = await _client.SendAsync(guestRequest);

        Assert.Equal(HttpStatusCode.Created, guestResponse.StatusCode);
        var guestBody = await guestResponse.Content.ReadFromJsonAsync<ApiResponse<GuestDto>>();
        Assert.NotNull(guestBody);
        Assert.True(guestBody!.Success);
        var maKhach = guestBody.Data!.MaKhach;
        Assert.False(string.IsNullOrWhiteSpace(maKhach));

        using var checkInRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/check-ins")
        {
            Content = JsonContent.Create(new WalkInCheckInRequest
            {
                MaKhach = maKhach,
                NgayTraDuKien = DateOnly.FromDateTime(DateTime.Today).AddDays(1),
                Khach = new List<CheckInGuestInfo>
                {
                    new() { MaPhong = "P401", SoNguoi = 1 }
                }
            })
        };
        checkInRequest.Headers.Authorization = authHeader;
        var checkInResponse = await _client.SendAsync(checkInRequest);

        Assert.Equal(HttpStatusCode.Created, checkInResponse.StatusCode);
        var checkInBody = await checkInResponse.Content.ReadFromJsonAsync<ApiResponse<CheckInResultDto>>();
        Assert.NotNull(checkInBody);
        Assert.True(checkInBody!.Success);
        var maPhieuNhan = checkInBody.Data!.MaPhieuNhan;
        Assert.False(string.IsNullOrWhiteSpace(maPhieuNhan));
        Assert.Single(checkInBody.Data.PhongDaNhan);
        Assert.Equal("P401", checkInBody.Data.PhongDaNhan[0].MaPhong);
        Assert.Equal("OC", checkInBody.Data.PhongDaNhan[0].TinhTrangPhong);

        using var serviceRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/stays/{maPhieuNhan}/P401/services")
        {
            Content = JsonContent.Create(new AddStayServiceRequest
            {
                MaDV = "DV01",
                SoLuong = 2
            })
        };
        serviceRequest.Headers.Authorization = authHeader;
        var serviceResponse = await _client.SendAsync(serviceRequest);

        Assert.Equal(HttpStatusCode.Created, serviceResponse.StatusCode);
        var serviceBody = await serviceResponse.Content.ReadFromJsonAsync<ApiResponse<StayServiceUsageDto>>();
        Assert.NotNull(serviceBody);
        Assert.True(serviceBody!.Success);

        using var checkOutRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/stays/{maPhieuNhan}/P401/check-out")
        {
            Content = JsonContent.Create(new { })
        };
        checkOutRequest.Headers.Authorization = authHeader;
        var checkOutResponse = await _client.SendAsync(checkOutRequest);

        Assert.Equal(HttpStatusCode.OK, checkOutResponse.StatusCode);
        var checkOutBody = await checkOutResponse.Content.ReadFromJsonAsync<ApiResponse<CheckOutResultDto>>();
        Assert.NotNull(checkOutBody);
        Assert.True(checkOutBody!.Success);
        Assert.Equal("DA_TRA_PHONG", checkOutBody.Data!.TrangThai);
        Assert.Equal("VD", checkOutBody.Data.TinhTrangPhong);
        Assert.False(string.IsNullOrWhiteSpace(checkOutBody.Data.MaHoaDon));
        var maHoaDon = checkOutBody.Data.MaHoaDon!;

        using var invoiceRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/invoices/{maHoaDon}");
        invoiceRequest.Headers.Authorization = authHeader;
        var invoiceResponse = await _client.SendAsync(invoiceRequest);

        Assert.Equal(HttpStatusCode.OK, invoiceResponse.StatusCode);
        var invoiceBody = await invoiceResponse.Content.ReadFromJsonAsync<ApiResponse<InvoiceDto>>();
        Assert.NotNull(invoiceBody);
        Assert.True(invoiceBody!.Success);
        Assert.Equal(maPhieuNhan, invoiceBody.Data!.MaPhieuNhan);
        Assert.Equal(maKhach, invoiceBody.Data.MaKhach);
        Assert.True(invoiceBody.Data.TienDV > 0);
        Assert.Equal(0m, invoiceBody.Data.TienDaCoc);
        Assert.Equal(invoiceBody.Data.TienPhong + invoiceBody.Data.TienDV + invoiceBody.Data.PhuThu, invoiceBody.Data.TongTien);
    }
}
