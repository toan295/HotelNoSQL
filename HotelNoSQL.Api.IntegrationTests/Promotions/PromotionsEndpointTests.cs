using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Promotions;

namespace HotelNoSQL.Api.IntegrationTests.Promotions;

[Collection(IntegrationTestCollection.Name)]
public class PromotionsEndpointTests
{
    private readonly HttpClient _client;

    public PromotionsEndpointTests(IntegrationTestFixture fixture)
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
    public async Task GetActive_KhongCanDangNhap_TraDanhSachDangHieuLuc()
    {
        var response = await _client.GetAsync("/api/v1/promotions/active");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<PromotionDto>>>();
        var maKmList = body!.Data!.Select(x => x.MaKM).ToList();

        Assert.Contains("KM01", maKmList);
        Assert.DoesNotContain("KM03", maKmList);
        Assert.DoesNotContain("KM06", maKmList);
    }


    [Fact]
    public async Task GetAll_QuanLy_HopLe_Tra200VaDuDanhSach()
    {
        var auth = await DangNhapAsync("quanly");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/promotions");
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<PromotionDto>>>();
        var maKmList = body!.Data!.Select(x => x.MaKM).ToList();
        Assert.Contains("KM03", maKmList);
        Assert.Contains("KM06", maKmList);
    }

    [Fact]
    public async Task GetAll_KhongPhaiQuanLy_Tra403()
    {
        var auth = await DangNhapAsync("letan");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/promotions");
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }


    [Fact]
    public async Task Create_QuanLy_HopLe_Tra201()
    {
        var auth = await DangNhapAsync("quanly");
        var homNay = DateOnly.FromDateTime(DateTime.Now);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/promotions")
        {
            Content = JsonContent.Create(new PromotionRequest
            {
                TenKM = "Khuyến mãi test đợt 4",
                LoaiKM = "PHAN_TRAM",
                PhanTramKM = 12m,
                GiaTri = 12m,
                NgayBatDau = homNay,
                NgayKetThuc = homNay.AddDays(30),
                DieuKien = "Test case đợt 4 — CRUD PromotionsController.",
                SoLuongGioiHan = 10
            })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<PromotionDto>>();
        Assert.StartsWith("KM", body!.Data!.MaKM);
        Assert.Equal(0, body.Data.SoLuongDaSuDung);
    }

    [Fact]
    public async Task Create_KhongPhaiQuanLy_Tra403()
    {
        var auth = await DangNhapAsync("letan");
        var homNay = DateOnly.FromDateTime(DateTime.Now);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/promotions")
        {
            Content = JsonContent.Create(new PromotionRequest
            {
                TenKM = "Không được phép tạo",
                LoaiKM = "PHAN_TRAM",
                PhanTramKM = 5m,
                GiaTri = 5m,
                NgayBatDau = homNay,
                NgayKetThuc = homNay.AddDays(10)
            })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_ThieuGiaTri_Tra400()
    {
        var auth = await DangNhapAsync("quanly");
        var homNay = DateOnly.FromDateTime(DateTime.Now);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/promotions")
        {
            Content = JsonContent.Create(new PromotionRequest
            {
                TenKM = "Thiếu giá trị",
                LoaiKM = "PHAN_TRAM",
                GiaTri = null,
                NgayBatDau = homNay,
                NgayKetThuc = homNay.AddDays(10)
            })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("THIEU_GIA_TRI_KHUYEN_MAI", body!.Error.Code);
    }

    [Fact]
    public async Task Create_LoaiKhuyenMaiKhongHopLe_Tra400()
    {
        var auth = await DangNhapAsync("quanly");
        var homNay = DateOnly.FromDateTime(DateTime.Now);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/promotions")
        {
            Content = JsonContent.Create(new PromotionRequest
            {
                TenKM = "Loại không hợp lệ",
                LoaiKM = "KHONG_TON_TAI",
                GiaTri = 10m,
                NgayBatDau = homNay,
                NgayKetThuc = homNay.AddDays(10)
            })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("LOAI_KHUYEN_MAI_KHONG_HOP_LE", body!.Error.Code);
    }

    [Fact]
    public async Task Create_NgayKetThucTruocNgayBatDau_Tra400()
    {
        var auth = await DangNhapAsync("quanly");
        var homNay = DateOnly.FromDateTime(DateTime.Now);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/promotions")
        {
            Content = JsonContent.Create(new PromotionRequest
            {
                TenKM = "Ngày không hợp lệ",
                LoaiKM = "PHAN_TRAM",
                PhanTramKM = 10m,
                GiaTri = 10m,
                NgayBatDau = homNay,
                NgayKetThuc = homNay.AddDays(-1)
            })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHOANG_NGAY_KHONG_HOP_LE", body!.Error.Code);
    }


    [Fact]
    public async Task Update_QuanLy_HopLe_Tra200()
    {
        var auth = await DangNhapAsync("quanly");
        var homNay = DateOnly.FromDateTime(DateTime.Now);

        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/promotions")
        {
            Content = JsonContent.Create(new PromotionRequest
            {
                TenKM = "Khuyến mãi trước khi update",
                LoaiKM = "SO_TIEN_CO_DINH",
                GiaTri = 50000m,
                NgayBatDau = homNay,
                NgayKetThuc = homNay.AddDays(20),
                SoLuongGioiHan = 5
            })
        };
        createRequest.Headers.Authorization = auth;
        var createResponse = await _client.SendAsync(createRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ApiResponse<PromotionDto>>();
        var maKM = created!.Data!.MaKM;

        using var updateRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/promotions/{maKM}")
        {
            Content = JsonContent.Create(new PromotionRequest
            {
                TenKM = "Đã cập nhật tên",
                LoaiKM = "SO_TIEN_CO_DINH",
                GiaTri = 80000m,
                NgayBatDau = homNay,
                NgayKetThuc = homNay.AddDays(25),
                SoLuongGioiHan = 8
            })
        };
        updateRequest.Headers.Authorization = auth;
        var updateResponse = await _client.SendAsync(updateRequest);

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<ApiResponse<PromotionDto>>();
        Assert.Equal(maKM, updated!.Data!.MaKM);
        Assert.Equal("Đã cập nhật tên", updated.Data.TenKM);
        Assert.Equal(80000m, updated.Data.GiaTri);
    }

    [Fact]
    public async Task Update_KhongTonTai_Tra404()
    {
        var auth = await DangNhapAsync("quanly");
        var homNay = DateOnly.FromDateTime(DateTime.Now);
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/promotions/KM_KHONG_TON_TAI")
        {
            Content = JsonContent.Create(new PromotionRequest
            {
                TenKM = "Không tồn tại",
                LoaiKM = "PHAN_TRAM",
                PhanTramKM = 5m,
                GiaTri = 5m,
                NgayBatDau = homNay,
                NgayKetThuc = homNay.AddDays(10)
            })
        };
        request.Headers.Authorization = auth;
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_TIM_THAY_KHUYEN_MAI", body!.Error.Code);
    }
}
