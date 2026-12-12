using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Common;
using Microsoft.IdentityModel.Tokens;

namespace HotelNoSQL.Api.IntegrationTests.Contract;

[Collection(IntegrationTestCollection.Name)]
public class ContractNegativeTests
{
    private readonly HttpClient _client;

    public ContractNegativeTests(IntegrationTestFixture fixture)
    {
        _client = fixture.Client;
    }

    public static IEnumerable<object?[]> EndpointNhanJson() => new List<object?[]>
    {
        new object?[] { "POST", "/api/v1/auth/register", null },
        new object?[] { "POST", "/api/v1/auth/login", null },
        new object?[] { "POST", "/api/v1/auth/refresh", null },
        new object?[] { "POST", "/api/v1/chatbot/ask", null },
        new object?[] { "POST", "/api/v1/bookings", "letan" },
        new object?[] { "POST", "/api/v1/check-ins", "letan" },
        new object?[] { "POST", "/api/v1/guests", "letan" },
        new object?[] { "PUT", "/api/v1/guests/KH01", "letan" },
        new object?[] { "PUT", "/api/v1/users/me", "0912345678" },
        new object?[] { "POST", "/api/v1/invoices/HD_KHONG_TON_TAI/payments", "letan" },
        new object?[] { "POST", "/api/v1/stays/PN_KHONG_TON_TAI/P101/services", "letan" },
        new object?[] { "POST", "/api/v1/stays/PN_KHONG_TON_TAI/P101/change-room", "letan" },
        new object?[] { "POST", "/api/v1/stays/PN_KHONG_TON_TAI/P101/check-out", "letan" },
        new object?[] { "POST", "/api/v1/promotions", "quanly" },
        new object?[] { "PUT", "/api/v1/promotions/KM01", "quanly" },
        new object?[] { "POST", "/api/v1/room-types", "quanly" },
        new object?[] { "PUT", "/api/v1/room-types/LP01", "quanly" },
        new object?[] { "POST", "/api/v1/rooms", "quanly" },
        new object?[] { "PUT", "/api/v1/rooms/P101", "quanly" },
        new object?[] { "PATCH", "/api/v1/rooms/P101/status", "letan" },
        new object?[] { "POST", "/api/v1/services", "quanly" },
        new object?[] { "PUT", "/api/v1/services/DV01", "quanly" },
        new object?[] { "POST", "/api/v1/rooms/P101/facilities", "quanly" },
        new object?[] { "PUT", "/api/v1/facilities/CSVC001", "quanly" },
        new object?[] { "POST", "/api/v1/roles", "quanly" },
        new object?[] { "PUT", "/api/v1/roles/1", "quanly" },
        new object?[] { "PUT", "/api/v1/employees/NV05/roles", "quanly" },
    };

    private readonly Dictionary<string, AuthenticationHeaderValue> _tokenCache = new();

    private async Task<AuthenticationHeaderValue?> DangNhapAsync(string? tenDangNhap)
    {
        if (tenDangNhap is null) return null;
        if (_tokenCache.TryGetValue(tenDangNhap, out var daCo)) return daCo;

        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            TenDangNhap = tenDangNhap,
            MatKhau = "Demo@123"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResultDto>>();
        var header = new AuthenticationHeaderValue("Bearer", body!.Data!.AccessToken);
        _tokenCache[tenDangNhap] = header;
        return header;
    }

    private async Task<HttpResponseMessage> GuiNoiDungThoAsync(string method, string url, string? tenDangNhap, HttpContent? content)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url) { Content = content };
        request.Headers.Authorization = await DangNhapAsync(tenDangNhap);
        return await _client.SendAsync(request);
    }

    private static async Task<ApiErrorResponse> DocEnvelopeLoiAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.NotNull(body.Error);
        Assert.False(string.IsNullOrWhiteSpace(body.Error.Code));
        Assert.False(string.IsNullOrWhiteSpace(body.Error.Message));
        return body;
    }

}
