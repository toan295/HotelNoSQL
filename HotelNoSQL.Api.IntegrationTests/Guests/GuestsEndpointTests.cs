using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Guests;

namespace HotelNoSQL.Api.IntegrationTests.Guests;

[Collection(IntegrationTestCollection.Name)]
public class GuestsEndpointTests
{
    private readonly HttpClient _client;

    public GuestsEndpointTests(IntegrationTestFixture fixture)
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

    private async Task<HttpResponseMessage> GuiAsync(HttpMethod method, string url, AuthenticationHeaderValue? auth, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        request.Headers.Authorization = auth;
        return await _client.SendAsync(request);
    }

    private async Task<GuestDto> TaoKhachRiengAsync(AuthenticationHeaderValue authLeTan, string hoTen, string soDT)
    {
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/guests", authLeTan, new GuestRequest
        {
            HoTen = hoTen,
            SoDT = soDT
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<GuestDto>>();
        return body!.Data!;
    }


    [Fact]
    public async Task Search_LeTan_TheoSoDT_Tra200DungMotKhach()
    {
        var auth = await DangNhapAsync("letan");
        var response = await GuiAsync(HttpMethod.Get, "/api/v1/guests?q=0905123456", auth);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<GuestDto>>>();
        var khach = Assert.Single(body!.Data!);
        Assert.Equal("KH01", khach.MaKhach);
        Assert.Equal("Đỗ Thị Hương", khach.HoTen);
    }

    [Fact]
    public async Task Search_QuanLy_PhanTrang_Tra200VaMetaDung()
    {
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Get, "/api/v1/guests?page=1&pageSize=5", auth);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<GuestDto>>>();
        Assert.Equal(5, body!.Data!.Count);

        var meta = Assert.IsType<JsonElement>(body.Meta);
        var totalItems = meta.GetProperty("totalItems").GetInt32();
        Assert.True(totalItems >= 15);
        Assert.Equal(1, meta.GetProperty("page").GetInt32());
        Assert.Equal(5, meta.GetProperty("pageSize").GetInt32());
        Assert.Equal((int)Math.Ceiling(totalItems / 5.0), meta.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task Search_ChuaDangNhap_Tra401()
    {
        var response = await GuiAsync(HttpMethod.Get, "/api/v1/guests", auth: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("CHUA_DANG_NHAP", body!.Error.Code);
    }


    [Fact]
    public async Task GetById_QuanLy_KhachSeed_Tra200CoLichSuLuuTru()
    {
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Get, "/api/v1/guests/KH01", auth);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<GuestDetailDto>>();
        Assert.Equal("KH01", body!.Data!.MaKhach);
        Assert.Equal("0905123456", body.Data.SoDT);
        Assert.NotNull(body.Data.LichSuLuuTru);
    }

    [Fact]
    public async Task GetById_KhongTonTai_Tra404()
    {
        var auth = await DangNhapAsync("letan");
        var response = await GuiAsync(HttpMethod.Get, "/api/v1/guests/KH_KHONG_TON_TAI", auth);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_TIM_THAY_KHACH_HANG", body!.Error.Code);
    }


    [Fact]
    public async Task Create_LeTan_HopLe_Tra201VaDaTrimDuLieu()
    {
        var auth = await DangNhapAsync("letan");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/guests", auth, new GuestRequest
        {
            HoTen = "  Khách Vãng Lai Đợt Sáu  ",
            SoDT = " 0396000001 ",
            CCCD = "079200000601",
            Email = "vanglai.dot6@example.com",
            DiaChi = "1 Đường Kiểm Thử, TP. Đà Lạt"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<GuestDto>>();
        Assert.StartsWith("KH", body!.Data!.MaKhach);
        Assert.Equal("Khách Vãng Lai Đợt Sáu", body.Data.HoTen);
        Assert.Equal("0396000001", body.Data.SoDT);

        var verify = await GuiAsync(HttpMethod.Get, $"/api/v1/guests/{body.Data.MaKhach}", auth);
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        var verifyBody = await verify.Content.ReadFromJsonAsync<ApiResponse<GuestDetailDto>>();
        Assert.Equal("079200000601", verifyBody!.Data!.CCCD);
        Assert.Empty(verifyBody.Data.LichSuLuuTru);
    }

    [Fact]
    public async Task Create_TrungSoDT_Tra409()
    {
        var auth = await DangNhapAsync("letan");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/guests", auth, new GuestRequest
        {
            HoTen = "Trùng SĐT với KH01",
            SoDT = "0905123456"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("SDT_DA_TON_TAI", body!.Error.Code);
        Assert.Equal("soDT", body.Error.Field);
    }

    [Fact]
    public async Task Create_HoTenRong_Tra400()
    {
        var auth = await DangNhapAsync("letan");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/guests", auth, new GuestRequest
        {
            HoTen = "   ",
            SoDT = "0396000003"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("THIEU_HO_TEN", body!.Error.Code);
        Assert.Equal("hoTen", body.Error.Field);
    }

    [Fact]
    public async Task Create_SoDTKhongHopLe_Tra400()
    {
        var auth = await DangNhapAsync("letan");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/guests", auth, new GuestRequest
        {
            HoTen = "SĐT có chữ",
            SoDT = "09abc12345"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("SO_DIEN_THOAI_KHONG_HOP_LE", body!.Error.Code);
    }

    [Fact]
    public async Task Create_EmailKhongHopLe_Tra400()
    {
        var auth = await DangNhapAsync("letan");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/guests", auth, new GuestRequest
        {
            HoTen = "Email sai định dạng",
            SoDT = "0396000004",
            Email = "khong-co-a-cong"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("EMAIL_KHONG_HOP_LE", body!.Error.Code);
    }


    [Fact]
    public async Task Update_LeTan_HopLe_Tra200VaDaLuu()
    {
        var authLeTan = await DangNhapAsync("letan");
        var khach = await TaoKhachRiengAsync(authLeTan, "Khách trước khi sửa", "0396000010");

        var response = await GuiAsync(HttpMethod.Put, $"/api/v1/guests/{khach.MaKhach}", authLeTan, new GuestRequest
        {
            HoTen = "Khách sau khi sửa",
            SoDT = "0396000011",
            CCCD = "079200000611",
            Email = "dasua.dot6@example.com",
            DiaChi = "2 Đường Kiểm Thử"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<GuestDto>>();
        Assert.Equal(khach.MaKhach, body!.Data!.MaKhach);

        var verify = await GuiAsync(HttpMethod.Get, $"/api/v1/guests/{khach.MaKhach}", authLeTan);
        var verifyBody = await verify.Content.ReadFromJsonAsync<ApiResponse<GuestDetailDto>>();
        Assert.Equal("Khách sau khi sửa", verifyBody!.Data!.HoTen);
        Assert.Equal("0396000011", verifyBody.Data.SoDT);
        Assert.Equal("079200000611", verifyBody.Data.CCCD);
        Assert.Equal("dasua.dot6@example.com", verifyBody.Data.Email);
    }

    [Fact]
    public async Task Update_QuanLy_GiuNguyenSoDTCuaChinhMinh_Tra200()
    {
        var authLeTan = await DangNhapAsync("letan");
        var khach = await TaoKhachRiengAsync(authLeTan, "Khách quản lý sửa", "0396000020");

        var authQuanLy = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Put, $"/api/v1/guests/{khach.MaKhach}", authQuanLy, new GuestRequest
        {
            HoTen = "Quản lý đã sửa tên",
            SoDT = "0396000020"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<GuestDto>>();
        Assert.Equal("Quản lý đã sửa tên", body!.Data!.HoTen);
        Assert.Equal("0396000020", body.Data.SoDT);
    }

    [Fact]
    public async Task Update_TrungSoDTKhachKhac_Tra409()
    {
        var authLeTan = await DangNhapAsync("letan");
        var khach = await TaoKhachRiengAsync(authLeTan, "Khách định lấy SĐT người khác", "0396000030");

        var response = await GuiAsync(HttpMethod.Put, $"/api/v1/guests/{khach.MaKhach}", authLeTan, new GuestRequest
        {
            HoTen = "Khách định lấy SĐT người khác",
            SoDT = "0905123456"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("SDT_DA_TON_TAI", body!.Error.Code);
    }

    [Fact]
    public async Task Update_KhongTonTai_Tra404()
    {
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Put, "/api/v1/guests/KH_KHONG_TON_TAI", auth, new GuestRequest
        {
            HoTen = "Không tồn tại",
            SoDT = "0396000040"
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_TIM_THAY_KHACH_HANG", body!.Error.Code);
    }

}
