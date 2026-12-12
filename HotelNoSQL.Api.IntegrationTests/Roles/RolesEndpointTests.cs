using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Roles;

namespace HotelNoSQL.Api.IntegrationTests.Roles;

[Collection(IntegrationTestCollection.Name)]
public class RolesEndpointTests
{
    private static readonly string[] VaiTroHeThong = { "QUAN_LY", "LE_TAN", "KHACH_HANG" };

    private readonly HttpClient _client;

    public RolesEndpointTests(IntegrationTestFixture fixture)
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

    private async Task<List<RoleDto>> LayVaiTroAsync(AuthenticationHeaderValue authQuanLy)
    {
        var response = await GuiAsync(HttpMethod.Get, "/api/v1/roles", authQuanLy);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<List<RoleDto>>>())!.Data!;
    }

    private async Task<Dictionary<string, int>> LayMaQuyenTheoTenAsync(AuthenticationHeaderValue authQuanLy)
    {
        var response = await GuiAsync(HttpMethod.Get, "/api/v1/permissions", authQuanLy);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<PermissionDto>>>();
        return body!.Data!.ToDictionary(x => x.TenQuyen, x => x.MaQuyen);
    }

    private async Task<RoleDto> TaoVaiTroRiengAsync(AuthenticationHeaderValue authQuanLy, string ten, List<int> maQuyen)
    {
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/roles", authQuanLy, new RoleRequest { TenVaiTro = ten, MaQuyen = maQuyen });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<RoleDto>>())!.Data!;
    }


    [Fact]
    public async Task GetRoles_LeTan_KhongDuQuyen_Tra403()
    {
        var auth = await DangNhapAsync("letan");
        var response = await GuiAsync(HttpMethod.Get, "/api/v1/roles", auth);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_CO_QUYEN", body!.Error.Code);
    }

    [Fact]
    public async Task GetPermissions_QuanLy_Tra200DuDanhMucQuyen()
    {
        var auth = await DangNhapAsync("quanly");
        var quyen = await LayMaQuyenTheoTenAsync(auth);

        Assert.Equal(15, quyen.Count);
        Assert.Contains("QUAN_TRI_HE_THONG", quyen.Keys);
        Assert.Contains("XEM_BAO_CAO", quyen.Keys);
    }


    [Fact]
    public async Task CreateRole_QuanLy_HopLe_Tra201VaLoaiQuyenTrung()
    {
        var auth = await DangNhapAsync("quanly");
        var quyen = await LayMaQuyenTheoTenAsync(auth);
        var maXemBaoCao = quyen["XEM_BAO_CAO"];

        var response = await GuiAsync(HttpMethod.Post, "/api/v1/roles", auth, new RoleRequest
        {
            TenVaiTro = "  VT_D7_TAO_MOI  ",
            MoTa = "Vai trò tạo bởi test đợt 7",
            MaQuyen = new List<int> { maXemBaoCao, maXemBaoCao }
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<RoleDto>>();
        Assert.True(body!.Data!.MaVaiTro > 0);
        Assert.Equal("VT_D7_TAO_MOI", body.Data.TenVaiTro);
        Assert.Equal(0, body.Data.SoNhanVien);
        var q = Assert.Single(body.Data.Quyen);
        Assert.Equal("XEM_BAO_CAO", q.TenQuyen);
    }

    [Fact]
    public async Task CreateRole_TrungTenVaiTroHeThong_Tra409()
    {
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/roles", auth, new RoleRequest { TenVaiTro = "LE_TAN" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("VAI_TRO_DA_TON_TAI", body!.Error.Code);
        Assert.Equal("tenVaiTro", body.Error.Field);
    }

    [Fact]
    public async Task CreateRole_TenRong_Tra400()
    {
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/roles", auth, new RoleRequest { TenVaiTro = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("THIEU_TEN_VAI_TRO", body!.Error.Code);
    }

    [Fact]
    public async Task CreateRole_TenQuaDai51KyTu_Tra400()
    {
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/roles", auth, new RoleRequest { TenVaiTro = "VT_D7_" + new string('X', 45) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("TEN_VAI_TRO_QUA_DAI", body!.Error.Code);
    }

    [Fact]
    public async Task CreateRole_QuyenKhongTonTai_Tra400VaKhongTaoVaiTro()
    {
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/roles", auth, new RoleRequest
        {
            TenVaiTro = "VT_D7_QUYEN_SAI",
            MaQuyen = new List<int> { 999999 }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("QUYEN_KHONG_TON_TAI", body!.Error.Code);

        var vaiTros = await LayVaiTroAsync(auth);
        Assert.DoesNotContain(vaiTros, x => x.TenVaiTro == "VT_D7_QUYEN_SAI");
    }


    [Fact]
    public async Task UpdateRole_QuanLy_DoiTenVaThayTheToanBoQuyen_Tra200()
    {
        var auth = await DangNhapAsync("quanly");
        var quyen = await LayMaQuyenTheoTenAsync(auth);
        var vaiTro = await TaoVaiTroRiengAsync(auth, "VT_D7_TRUOC_SUA",
            new List<int> { quyen["XEM_BAO_CAO"], quyen["QUAN_LY_PHONG"] });

        var response = await GuiAsync(HttpMethod.Put, $"/api/v1/roles/{vaiTro.MaVaiTro}", auth, new RoleRequest
        {
            TenVaiTro = "VT_D7_SAU_SUA",
            MoTa = "Đã sửa",
            MaQuyen = new List<int> { quyen["QUAN_LY_PHONG"], quyen["THAO_TAC_LE_TAN"] }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<RoleDto>>();
        Assert.Equal(vaiTro.MaVaiTro, body!.Data!.MaVaiTro);
        Assert.Equal("VT_D7_SAU_SUA", body.Data.TenVaiTro);
        Assert.Equal("Đã sửa", body.Data.MoTa);
        Assert.Equal(
            new[] { "QUAN_LY_PHONG", "THAO_TAC_LE_TAN" },
            body.Data.Quyen.Select(x => x.TenQuyen).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task UpdateRole_DoiTenVaiTroHeThong_Tra400()
    {
        var auth = await DangNhapAsync("quanly");
        var leTan = (await LayVaiTroAsync(auth)).Single(x => x.TenVaiTro == "LE_TAN");

        var response = await GuiAsync(HttpMethod.Put, $"/api/v1/roles/{leTan.MaVaiTro}", auth, new RoleRequest
        {
            TenVaiTro = "LE_TAN_DOI_TEN",
            MaQuyen = leTan.Quyen.Select(x => x.MaQuyen).ToList()
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("VAI_TRO_HE_THONG", body!.Error.Code);
    }

    [Fact]
    public async Task UpdateRole_TrungTenVaiTroKhac_Tra409()
    {
        var auth = await DangNhapAsync("quanly");
        var vaiTro = await TaoVaiTroRiengAsync(auth, "VT_D7_DOI_TEN_TRUNG", new List<int>());

        var response = await GuiAsync(HttpMethod.Put, $"/api/v1/roles/{vaiTro.MaVaiTro}", auth, new RoleRequest { TenVaiTro = "LE_TAN" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("VAI_TRO_DA_TON_TAI", body!.Error.Code);
    }

    [Fact]
    public async Task UpdateRole_KhongTonTai_Tra404()
    {
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Put, "/api/v1/roles/999999", auth, new RoleRequest { TenVaiTro = "VT_D7_KHONG_TON_TAI" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_TIM_THAY_VAI_TRO", body!.Error.Code);
    }


    [Fact]
    public async Task GetEmployees_QuanLy_Tra200CoTenDangNhap()
    {
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Get, "/api/v1/employees", auth);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<EmployeeDto>>>();
        var nv01 = body!.Data!.Single(x => x.MaNV == "NV01");
        Assert.Equal("quanly", nv01.TenDangNhap);
        Assert.Equal("QUAN_LY", nv01.TenVaiTro);
        Assert.Contains(body.Data!, x => x.MaNV == "NV05" && x.TenDangNhap == "letan2");
    }


    [Fact]
    public async Task ChangeEmployeeRole_HopLe_CoHieuLucNgay()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var vaiTros = await LayVaiTroAsync(authQuanLy);
        var maLeTan = vaiTros.Single(x => x.TenVaiTro == "LE_TAN").MaVaiTro;
        var vaiTroRieng = await TaoVaiTroRiengAsync(authQuanLy, "VT_DOI_VAI_TRO_HIEU_LUC", new List<int>());
        var maKeToan = vaiTroRieng.MaVaiTro;

        var tokenCu = await DangNhapAsync("letan2");

        try
        {
            var response = await GuiAsync(HttpMethod.Put, "/api/v1/employees/NV05/roles", authQuanLy,
                new ChangeEmployeeRoleRequest { MaVaiTro = maKeToan });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<ApiResponse<ChangeEmployeeRoleResultDto>>();
            Assert.Equal("LE_TAN", body!.Data!.VaiTroCu);
            Assert.Equal("VT_DOI_VAI_TRO_HIEU_LUC", body.Data.NhanVien.TenVaiTro);
            Assert.False(string.IsNullOrWhiteSpace(body.Data.GhiChu));

            var voiTokenCu = await GuiAsync(HttpMethod.Get, "/api/v1/guests?pageSize=1", tokenCu);
            Assert.Equal(HttpStatusCode.Forbidden, voiTokenCu.StatusCode);

            var tokenMoi = await DangNhapAsync("letan2");
            var voiTokenMoi = await GuiAsync(HttpMethod.Get, "/api/v1/guests?pageSize=1", tokenMoi);
            Assert.Equal(HttpStatusCode.Forbidden, voiTokenMoi.StatusCode);
        }
        finally
        {
            var khoiPhuc = await GuiAsync(HttpMethod.Put, "/api/v1/employees/NV05/roles", authQuanLy,
                new ChangeEmployeeRoleRequest { MaVaiTro = maLeTan });
            Assert.Equal(HttpStatusCode.OK, khoiPhuc.StatusCode);
        }
    }

    [Fact]
    public async Task ChangeEmployeeRole_TuDoiVaiTroChinhMinh_Tra400()
    {
        var auth = await DangNhapAsync("quanly");
        var maKeToan = (await LayVaiTroAsync(auth)).Single(x => x.TenVaiTro == "LE_TAN").MaVaiTro;

        var response = await GuiAsync(HttpMethod.Put, "/api/v1/employees/NV01/roles", auth,
            new ChangeEmployeeRoleRequest { MaVaiTro = maKeToan });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_THE_TU_DOI_VAI_TRO_CUA_CHINH_MINH", body!.Error.Code);
    }

    [Fact]
    public async Task ChangeEmployeeRole_GanVaiTroKhachHang_Tra400()
    {
        var auth = await DangNhapAsync("quanly");
        var maKhachHang = (await LayVaiTroAsync(auth)).Single(x => x.TenVaiTro == "KHACH_HANG").MaVaiTro;

        var response = await GuiAsync(HttpMethod.Put, "/api/v1/employees/NV05/roles", auth,
            new ChangeEmployeeRoleRequest { MaVaiTro = maKhachHang });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("VAI_TRO_KHONG_HOP_LE", body!.Error.Code);
    }

    [Fact]
    public async Task ChangeEmployeeRole_NhanVienKhongTonTai_Tra404()
    {
        var auth = await DangNhapAsync("quanly");
        var maLeTan = (await LayVaiTroAsync(auth)).Single(x => x.TenVaiTro == "LE_TAN").MaVaiTro;

        var response = await GuiAsync(HttpMethod.Put, "/api/v1/employees/NV_KHONG_TON_TAI/roles", auth,
            new ChangeEmployeeRoleRequest { MaVaiTro = maLeTan });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_TIM_THAY_NHAN_VIEN", body!.Error.Code);
    }

    [Fact]
    public async Task ChangeEmployeeRole_VaiTroKhongTonTai_Tra404()
    {
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Put, "/api/v1/employees/NV05/roles", auth,
            new ChangeEmployeeRoleRequest { MaVaiTro = 999999 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("KHONG_TIM_THAY_VAI_TRO", body!.Error.Code);
        Assert.Equal("maVaiTro", body.Error.Field);
    }

    [Fact]
    public async Task ChangeEmployeeRole_LeTan_KhongDuQuyen_Tra403()
    {
        var auth = await DangNhapAsync("letan");
        var response = await GuiAsync(HttpMethod.Put, "/api/v1/employees/NV05/roles", auth,
            new ChangeEmployeeRoleRequest { MaVaiTro = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
