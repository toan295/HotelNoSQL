using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Common;

namespace HotelNoSQL.Api.IntegrationTests.Auth;

[Collection(IntegrationTestCollection.Name)]
public class AuthEndpointTests
{
    private readonly HttpClient _client;

    public AuthEndpointTests(IntegrationTestFixture fixture)
    {
        _client = fixture.Client;
    }

    [Fact]
    public async Task Login_TaiKhoanSeedDungMatKhau_Tra200VaAccessToken()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            TenDangNhap = "quanly",
            MatKhau = "Demo@123"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResultDto>>();
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.False(string.IsNullOrWhiteSpace(body.Data!.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(body.Data.RefreshToken));
        Assert.True(body.Data.ExpiresInMinutes > 0);
    }

    [Fact]
    public async Task Login_SaiMatKhau_Tra401DungEnvelopeLoi()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            TenDangNhap = "letan",
            MatKhau = "sai-mat-khau-chac-chan-khong-dung"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.Equal("SAI_TAI_KHOAN_MAT_KHAU", body.Error.Code);
    }

    [Fact]
    public async Task Login_TenDangNhapKhongTonTai_Tra401()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            TenDangNhap = "khong-ton-tai-999",
            MatKhau = "bat-ky-mat-khau"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("SAI_TAI_KHOAN_MAT_KHAU", body!.Error.Code);
    }

    [Fact]
    public async Task TruyCap_EndpointYeuCauDangNhap_KhongCoToken_Tra401CHUA_DANG_NHAP()
    {
        var response = await _client.GetAsync("/api/v1/users/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("CHUA_DANG_NHAP", body!.Error.Code);
    }

    [Fact]
    public async Task DangNhap_RoiTruyCapEndpointSaiVaiTro_Tra403KHONG_CO_QUYEN()
    {
        var loginResponse = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            TenDangNhap = "quanly",
            MatKhau = "Demo@123"
        });
        var loginBody = await loginResponse.Content.ReadFromJsonAsync<ApiResponse<LoginResultDto>>();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/users/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginBody!.Data!.AccessToken);
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_CO_QUYEN", body!.Error.Code);
    }
}
