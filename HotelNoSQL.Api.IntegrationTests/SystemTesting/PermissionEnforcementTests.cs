using System.Net;
using HotelNoSQL.Api.DTOs.Roles;
using HotelNoSQL.Domain;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class PermissionEnforcementTests : SystemTestBase
{
    public PermissionEnforcementTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private async Task<Dictionary<string, int>> MaQuyenAsync(System.Net.Http.Headers.AuthenticationHeaderValue auth)
        => (await DocDataAsync<List<PermissionDto>>(await GuiAsync(HttpMethod.Get, "/api/v1/permissions", auth), HttpStatusCode.OK))
            .ToDictionary(x => x.TenQuyen, x => x.MaQuyen);

    private async Task<int> MaVaiTroAsync(System.Net.Http.Headers.AuthenticationHeaderValue auth, string ten)
        => (await DocDataAsync<List<RoleDto>>(await GuiAsync(HttpMethod.Get, "/api/v1/roles", auth), HttpStatusCode.OK)).Single(x => x.TenVaiTro == ten).MaVaiTro;

    private async Task<MyPermissionsDto> QuyenCuaToiAsync(System.Net.Http.Headers.AuthenticationHeaderValue auth)
        => await DocDataAsync<MyPermissionsDto>(await GuiAsync(HttpMethod.Get, "/api/v1/auth/permissions", auth), HttpStatusCode.OK);

    private async Task<HttpStatusCode> StatusAsync(HttpMethod method, string url, System.Net.Http.Headers.AuthenticationHeaderValue auth, object? body = null)
        => (await GuiAsync(method, url, auth, body)).StatusCode;

    [Fact]
    public async Task ChinhQuyenVaiTro_CoHieuLucNgay_KhongCanDangNhapLai()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var quyen = await MaQuyenAsync(authQuanLy);

        var vaiTro = await DocDataAsync<RoleDto>(await GuiAsync(HttpMethod.Post, "/api/v1/roles", authQuanLy, new RoleRequest
        {
            TenVaiTro = "VT_PQ_THAT", MoTa = "Vai trò test phân quyền thật", MaQuyen = new List<int> { quyen["XEM_PHONG"] }
        }), HttpStatusCode.Created);
        var maVaiTroLeTan = await MaVaiTroAsync(authQuanLy, "LE_TAN");
        try
        {
            await DocDataAsync<ChangeEmployeeRoleResultDto>(await GuiAsync(HttpMethod.Put, "/api/v1/employees/NV05/roles", authQuanLy,
                new ChangeEmployeeRoleRequest { MaVaiTro = vaiTro.MaVaiTro }), HttpStatusCode.OK);

            var auth = await DangNhapAsync("letan2");

            Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Get, "/api/v1/rooms", auth));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Patch, "/api/v1/rooms/P101/status", auth, new { tinhTrang = "VD" }));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Get, "/api/v1/reports/revenue?from=2026-01-01&to=2026-12-31", auth));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Get, "/api/v1/invoices", auth));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Get, "/api/v1/roles", auth));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Get, "/api/v1/guests", auth));

            await DocDataAsync<RoleDto>(await GuiAsync(HttpMethod.Put, $"/api/v1/roles/{vaiTro.MaVaiTro}", authQuanLy, new RoleRequest
            {
                TenVaiTro = "VT_PQ_THAT", MoTa = vaiTro.MoTa,
                MaQuyen = new List<int> { quyen["XEM_PHONG"], quyen["XEM_BAO_CAO"], quyen["XEM_KHACH_HANG"] }
            }), HttpStatusCode.OK);
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Get, "/api/v1/reports/revenue?from=2026-01-01&to=2026-12-31", auth));
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Get, "/api/v1/guests", auth));
            Assert.Contains("XEM_BAO_CAO", (await QuyenCuaToiAsync(auth)).Quyen);

            await DocDataAsync<RoleDto>(await GuiAsync(HttpMethod.Put, $"/api/v1/roles/{vaiTro.MaVaiTro}", authQuanLy, new RoleRequest
            {
                TenVaiTro = "VT_PQ_THAT", MoTa = vaiTro.MoTa, MaQuyen = new List<int> { quyen["XEM_PHONG"], quyen["XEM_KHACH_HANG"] }
            }), HttpStatusCode.OK);
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Get, "/api/v1/reports/revenue?from=2026-01-01&to=2026-12-31", auth));
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Get, "/api/v1/guests", auth));
            Assert.DoesNotContain("XEM_BAO_CAO", (await QuyenCuaToiAsync(auth)).Quyen);
        }
        finally
        {
            await GuiAsync(HttpMethod.Put, "/api/v1/employees/NV05/roles", authQuanLy, new ChangeEmployeeRoleRequest { MaVaiTro = maVaiTroLeTan });
        }
    }

    [Fact]
    public async Task ChotAnToan_QuanLyKhongTuGoQuyenQuanTri_KhachHangKhongDuocGanQuyen()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var quyen = await MaQuyenAsync(authQuanLy);
        var maQuanLy = await MaVaiTroAsync(authQuanLy, "QUAN_LY");
        var maKhach = await MaVaiTroAsync(authQuanLy, "KHACH_HANG");

        await DocLoiAsync(await GuiAsync(HttpMethod.Put, $"/api/v1/roles/{maQuanLy}", authQuanLy,
            new RoleRequest { TenVaiTro = "QUAN_LY", MaQuyen = new List<int> { quyen["XEM_PHONG"], quyen["XEM_BAO_CAO"] } }),
            HttpStatusCode.BadRequest, "QUAN_LY_PHAI_CO_QUYEN_QUAN_TRI");
        await DocLoiAsync(await GuiAsync(HttpMethod.Put, $"/api/v1/roles/{maKhach}", authQuanLy,
            new RoleRequest { TenVaiTro = "KHACH_HANG", MaQuyen = new List<int> { quyen["XEM_PHONG"] } }),
            HttpStatusCode.BadRequest, "KHACH_HANG_KHONG_CO_QUYEN_NHAN_VIEN");

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Get, "/api/v1/roles", authQuanLy));
    }

}
