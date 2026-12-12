using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Facilities;

namespace HotelNoSQL.Api.IntegrationTests.Facilities;

[Collection(IntegrationTestCollection.Name)]
public class FacilitiesEndpointTests
{
    private readonly HttpClient _client;

    public FacilitiesEndpointTests(IntegrationTestFixture fixture)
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
    public async Task GetByRoom_LeTan_HopLe_Tra200VaDuDanhSach()
    {
        var auth = await DangNhapAsync("letan");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/rooms/P101/facilities");
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<FacilityDto>>>();
        Assert.NotEmpty(body!.Data!);
        Assert.All(body.Data, x => Assert.Equal("P101", x.MaPhong));
    }

    [Fact]
    public async Task GetByRoom_KhongTonTaiPhong_Tra404()
    {
        var auth = await DangNhapAsync("quanly");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/rooms/P_KHONG_TON_TAI/facilities");
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_TIM_THAY_PHONG", body!.Error.Code);
    }


    [Fact]
    public async Task CreateForRoom_QuanLy_HopLe_Tra201()
    {
        var auth = await DangNhapAsync("quanly");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms/P102/facilities")
        {
            Content = JsonContent.Create(new FacilityRequest
            {
                Ten = "Gương soi toàn thân",
                SoLuong = 1,
                TinhTrang = "TOT"
            })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<FacilityDto>>();
        Assert.StartsWith("CSVC", body!.Data!.MaSo);
        Assert.Equal("P102", body.Data.MaPhong);
    }

    [Fact]
    public async Task CreateForRoom_KhongPhaiQuanLy_Tra403()
    {
        var auth = await DangNhapAsync("letan");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms/P101/facilities")
        {
            Content = JsonContent.Create(new FacilityRequest
            {
                Ten = "Không được phép tạo",
                SoLuong = 1,
                TinhTrang = "TOT"
            })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateForRoom_KhongTonTaiPhong_Tra404()
    {
        var auth = await DangNhapAsync("quanly");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms/P_KHONG_TON_TAI/facilities")
        {
            Content = JsonContent.Create(new FacilityRequest
            {
                Ten = "Phòng không tồn tại",
                SoLuong = 1,
                TinhTrang = "TOT"
            })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_TIM_THAY_PHONG", body!.Error.Code);
    }


    [Fact]
    public async Task Update_QuanLy_HopLe_Tra200()
    {
        var auth = await DangNhapAsync("quanly");

        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms/P102/facilities")
        {
            Content = JsonContent.Create(new FacilityRequest
            {
                Ten = "CSVC trước khi update",
                SoLuong = 1,
                TinhTrang = "TOT"
            })
        };
        createRequest.Headers.Authorization = auth;
        var createResponse = await _client.SendAsync(createRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ApiResponse<FacilityDto>>();
        var maSo = created!.Data!.MaSo;

        using var updateRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/facilities/{maSo}")
        {
            Content = JsonContent.Create(new FacilityRequest
            {
                Ten = "Đã cập nhật tên CSVC",
                SoLuong = 2,
                TinhTrang = "HONG_DANG_SUA"
            })
        };
        updateRequest.Headers.Authorization = auth;
        var updateResponse = await _client.SendAsync(updateRequest);

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<ApiResponse<FacilityDto>>();
        Assert.Equal(maSo, updated!.Data!.MaSo);
        Assert.Equal("Đã cập nhật tên CSVC", updated.Data.Ten);
        Assert.Equal(2, updated.Data.SoLuong);
        Assert.Equal("HONG_DANG_SUA", updated.Data.TinhTrang);
    }

    [Fact]
    public async Task Update_KhongTonTai_Tra404()
    {
        var auth = await DangNhapAsync("quanly");
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/facilities/CSVC_KHONG_TON_TAI")
        {
            Content = JsonContent.Create(new FacilityRequest
            {
                Ten = "Không tồn tại",
                SoLuong = 1,
                TinhTrang = "TOT"
            })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_TIM_THAY_CO_SO_VAT_CHAT", body!.Error.Code);
    }


    [Fact]
    public async Task Delete_QuanLy_HopLe_Tra204()
    {
        var auth = await DangNhapAsync("quanly");

        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms/P102/facilities")
        {
            Content = JsonContent.Create(new FacilityRequest
            {
                Ten = "CSVC sẽ bị xóa",
                SoLuong = 1,
                TinhTrang = "TOT"
            })
        };
        createRequest.Headers.Authorization = auth;
        var createResponse = await _client.SendAsync(createRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ApiResponse<FacilityDto>>();
        var maSo = created!.Data!.MaSo;

        using var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/facilities/{maSo}");
        deleteRequest.Headers.Authorization = auth;
        var deleteResponse = await _client.SendAsync(deleteRequest);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        using var verifyRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/facilities/{maSo}")
        {
            Content = JsonContent.Create(new FacilityRequest { Ten = "x", SoLuong = 1, TinhTrang = "TOT" })
        };
        verifyRequest.Headers.Authorization = auth;
        var verifyResponse = await _client.SendAsync(verifyRequest);
        Assert.Equal(HttpStatusCode.NotFound, verifyResponse.StatusCode);
    }

    [Fact]
    public async Task Delete_KhongTonTai_Tra404()
    {
        var auth = await DangNhapAsync("quanly");
        using var request = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/facilities/CSVC_KHONG_TON_TAI");
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_TIM_THAY_CO_SO_VAT_CHAT", body!.Error.Code);
    }

    [Fact]
    public async Task Delete_KhongPhaiQuanLy_Tra403()
    {
        var auth = await DangNhapAsync("letan");
        using var request = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/facilities/CSVC001");
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
