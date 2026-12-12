using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Rooms;

namespace HotelNoSQL.Api.IntegrationTests.Rooms;

[Collection(IntegrationTestCollection.Name)]
public class RoomsEndpointTests
{
    private readonly HttpClient _client;

    public RoomsEndpointTests(IntegrationTestFixture fixture)
    {
        _client = fixture.Client;
    }

    private async Task<AuthenticationHeaderValue> DangNhapAsync(string tenDangNhap)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            TenDangNhap = tenDangNhap,
            MatKhau = "Demo@123"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResultDto>>();
        return new AuthenticationHeaderValue("Bearer", body!.Data!.AccessToken);
    }

    [Fact]
    public async Task Create_QuanLy_HopLe_Tra201VaPhongMoi()
    {
        var auth = await DangNhapAsync("quanly");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms")
        {
            Content = JsonContent.Create(new RoomRequest { TenPhong = "991", Tang = 9, MaLoai = "LP01" })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<RoomDto>>();
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.Equal("P991", body.Data!.MaPhong);
        Assert.Equal("991", body.Data.TenPhong);
        Assert.Equal(9, body.Data.Tang);
        Assert.Equal("LP01", body.Data.MaLoai);
        Assert.Equal("VC", body.Data.TinhTrang);
    }

    [Fact]
    public async Task Create_KhongPhaiQuanLy_Tra403()
    {
        var auth = await DangNhapAsync("letan");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms")
        {
            Content = JsonContent.Create(new RoomRequest { TenPhong = "992", Tang = 9, MaLoai = "LP01" })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_TenPhongDaTonTai_Tra409()
    {
        var auth = await DangNhapAsync("quanly");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms")
        {
            Content = JsonContent.Create(new RoomRequest { TenPhong = "101", Tang = 1, MaLoai = "LP01" })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.False(body!.Success);
        Assert.Equal("PHONG_DA_TON_TAI", body.Error.Code);
    }

    [Fact]
    public async Task Create_MaLoaiKhongTonTai_Tra404()
    {
        var auth = await DangNhapAsync("quanly");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms")
        {
            Content = JsonContent.Create(new RoomRequest { TenPhong = "993", Tang = 9, MaLoai = "LP_KHONG_TON_TAI" })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.False(body!.Success);
        Assert.Equal("KHONG_TIM_THAY_LOAI_PHONG", body.Error.Code);
    }

    [Fact]
    public async Task Update_QuanLy_HopLe_Tra200()
    {
        var auth = await DangNhapAsync("quanly");

        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms")
        {
            Content = JsonContent.Create(new RoomRequest { TenPhong = "994", Tang = 9, MaLoai = "LP01" })
        };
        createRequest.Headers.Authorization = auth;
        var createResponse = await _client.SendAsync(createRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var createBody = await createResponse.Content.ReadFromJsonAsync<ApiResponse<RoomDto>>();
        var maPhong = createBody!.Data!.MaPhong;

        using var updateRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/rooms/{maPhong}")
        {
            Content = JsonContent.Create(new RoomRequest { TenPhong = "994", Tang = 5, MaLoai = "LP02" })
        };
        updateRequest.Headers.Authorization = auth;
        var updateResponse = await _client.SendAsync(updateRequest);

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updateBody = await updateResponse.Content.ReadFromJsonAsync<ApiResponse<RoomDto>>();
        Assert.True(updateBody!.Success);
        Assert.Equal(maPhong, updateBody.Data!.MaPhong);
        Assert.Equal(5, updateBody.Data.Tang);
        Assert.Equal("LP02", updateBody.Data.MaLoai);
    }

    [Fact]
    public async Task Update_PhongKhongTonTai_Tra404()
    {
        var auth = await DangNhapAsync("quanly");

        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/rooms/P_KHONG_TON_TAI")
        {
            Content = JsonContent.Create(new RoomRequest { TenPhong = "x", Tang = 1, MaLoai = "LP01" })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_TIM_THAY_PHONG", body!.Error.Code);
    }

    [Fact]
    public async Task UpdateStatus_ChuyenKhongHopLe_VCsangOC_Tra422()
    {
        var quanLyAuth = await DangNhapAsync("quanly");

        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms")
        {
            Content = JsonContent.Create(new RoomRequest { TenPhong = "996", Tang = 9, MaLoai = "LP01" })
        };
        createRequest.Headers.Authorization = quanLyAuth;
        var createResponse = await _client.SendAsync(createRequest);
        var createBody = await createResponse.Content.ReadFromJsonAsync<ApiResponse<RoomDto>>();
        var maPhong = createBody!.Data!.MaPhong;

        var leTanAuth = quanLyAuth;
        using var statusRequest = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/rooms/{maPhong}/status")
        {
            Content = JsonContent.Create(new RoomStatusRequest { TinhTrang = "OC" })
        };
        statusRequest.Headers.Authorization = leTanAuth;
        var statusResponse = await _client.SendAsync(statusRequest);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, statusResponse.StatusCode);
        var statusBody = await statusResponse.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.False(statusBody!.Success);
        Assert.Equal("INVALID_STATUS_TRANSITION", statusBody.Error.Code);
    }

    [Fact]
    public async Task Delete_QuanLy_HopLe_Tra204VaKhongConTrongDanhSach()
    {
        var auth = await DangNhapAsync("quanly");

        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms")
        {
            Content = JsonContent.Create(new RoomRequest { TenPhong = "997", Tang = 9, MaLoai = "LP01" })
        };
        createRequest.Headers.Authorization = auth;
        var createResponse = await _client.SendAsync(createRequest);
        var createBody = await createResponse.Content.ReadFromJsonAsync<ApiResponse<RoomDto>>();
        var maPhong = createBody!.Data!.MaPhong;

        using var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/rooms/{maPhong}");
        deleteRequest.Headers.Authorization = auth;
        var deleteResponse = await _client.SendAsync(deleteRequest);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        using var updateAfterDeleteRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/rooms/{maPhong}")
        {
            Content = JsonContent.Create(new RoomRequest { TenPhong = "997", Tang = 9, MaLoai = "LP01" })
        };
        updateAfterDeleteRequest.Headers.Authorization = auth;
        var updateAfterDeleteResponse = await _client.SendAsync(updateAfterDeleteRequest);
        Assert.Equal(HttpStatusCode.NotFound, updateAfterDeleteResponse.StatusCode);
    }

}
