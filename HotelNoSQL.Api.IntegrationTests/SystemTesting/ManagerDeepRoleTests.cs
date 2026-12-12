using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Roles;
using HotelNoSQL.Domain;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerDeepRoleTests : ManagerDeep3Base
{
    private const string Mk = "Deep@Test2026";

    public ManagerDeepRoleTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private static string Sdt() => "0396" + (500000 + Seq()).ToString();
    private static string TenDn() => $"d3nv{Seq()}";

    private Task<KetQua> TaoVaiTroAsync(string ten, IEnumerable<int>? quyen = null, string? moTa = null, string? lyDo = null)
        => ThuAsync(HttpMethod.Post, "/api/v1/roles", AuthQuanLy, new { tenVaiTro = ten, moTa, maQuyen = quyen?.ToList() ?? new List<int>(), lyDo });

    private async Task<RoleDto> TaoVaiTroOkAsync(string ten, params string[] tenQuyen)
    {
        var ids = new List<int>();
        foreach (var q in tenQuyen) ids.Add(await MaQuyenAsync(q));
        var kq = await TaoVaiTroAsync(ten, ids);
        Assert.True(kq.Status == HttpStatusCode.Created, $"setup vai trò '{ten}': {(int)kq.Status} {kq.Raw}");
        return kq.Doc<RoleDto>()!;
    }

    private Task<KetQua> TaoNvAsync(string tenDn, int maVaiTro, string? soDt = null, string hoTen = "Nhân Viên D3", string chucVu = "Thử nghiệm", string? matKhau = null)
        => ThuAsync(HttpMethod.Post, "/api/v1/employees", AuthQuanLy, new { hoTen, soDT = soDt ?? Sdt(), chucVu, maVaiTro, tenDangNhap = tenDn, matKhau = matKhau ?? Mk });

    private async Task<EmployeeDto> TaoNvOkAsync(int maVaiTro, string? tenDn = null, string? matKhau = null)
    {
        var kq = await TaoNvAsync(tenDn ?? TenDn(), maVaiTro, matKhau: matKhau);
        Assert.True(kq.Status == HttpStatusCode.Created, $"setup nhân viên: {(int)kq.Status} {kq.Raw}");
        return kq.Doc<EmployeeDto>()!;
    }

    private async Task<List<EmployeeDto>> NhanViensAsync() => (await GetAsync("/api/v1/employees", AuthQuanLy)).Doc<List<EmployeeDto>>()!;

    private async Task<RoleDto> VaiTroAsync(int ma) => (await GetAsync("/api/v1/roles", AuthQuanLy)).Doc<List<RoleDto>>()!.Single(x => x.MaVaiTro == ma);

    private async Task<KetQua> DangNhapRawAsync(string tenDn, string matKhau) => await ThuAsync(HttpMethod.Post, "/api/v1/auth/login", null, new { tenDangNhap = tenDn, matKhau });

    private static string? TokenTu(KetQua kq, string truong) => kq.Status == HttpStatusCode.OK ? kq.Data().GetProperty(truong).GetString() : null;


}
