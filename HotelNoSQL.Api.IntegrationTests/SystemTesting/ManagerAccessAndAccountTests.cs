using System.Net;
using System.Net.Http.Json;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Roles;
using HotelNoSQL.Api.DTOs.RoomTypes;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerAccessAndAccountTests : ManagerTestBase
{
    private const string MatKhau = "MgrTest@2026";

    public ManagerAccessAndAccountTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }



    private async Task<int> MaVaiTroAsync(string ten)
        => (await LayAsync<List<RoleDto>>("/api/v1/roles", AuthQuanLy)).Single(x => x.TenVaiTro == ten).MaVaiTro;

    private CreateEmployeeRequest NhanVienMoi(string tenDN, string soDT, int maVaiTro, string matKhau = MatKhau) => new()
    {
        HoTen = $"Nhân viên {tenDN}", SoDT = soDT, ChucVu = "Nhân viên thử nghiệm", MaVaiTro = maVaiTro, TenDangNhap = tenDN, MatKhau = matKhau
    };

    [Fact]
    public async Task KhoaTaiKhoan_CoHieuLucNgay_MoKhoaDangNhapLaiDuoc()
    {
        await DangNhapCacVaiTroAsync();
        var moi = await DocDataAsync<EmployeeDto>(await GuiAsync(HttpMethod.Post, "/api/v1/employees", AuthQuanLy,
            NhanVienMoi("mgr.c1", "0398983001", await MaVaiTroAsync("LE_TAN"))), HttpStatusCode.Created);
        var auth = await DangNhapAsync("mgr.c1", MatKhau);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Get, "/api/v1/guests", auth));

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, "/api/v1/employees/NV01/lock", AuthQuanLy), HttpStatusCode.BadRequest, "KHONG_THE_TU_KHOA_TAI_KHOAN");
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Post, $"/api/v1/employees/{moi.MaNV}/lock", AuthLeTan));
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, "/api/v1/employees/NV999/lock", AuthQuanLy), HttpStatusCode.NotFound, "KHONG_TIM_THAY_NHAN_VIEN");

        var khoa = await DocDataAsync<EmployeeAccountResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/employees/{moi.MaNV}/lock", AuthQuanLy), HttpStatusCode.OK);
        Assert.Equal("BI_KHOA", khoa.NhanVien.TrangThaiTaiKhoan);
        Assert.False(khoa.NhanVien.CoPhienDangNhap);
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/employees/{moi.MaNV}/lock", AuthQuanLy), HttpStatusCode.Conflict, "TAI_KHOAN_DA_BI_KHOA");

        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Get, "/api/v1/guests", auth));
        var quyenKhiKhoa = await DocDataAsync<MyPermissionsDto>(await GuiAsync(HttpMethod.Get, "/api/v1/auth/permissions", auth), HttpStatusCode.OK);
        Assert.Empty(quyenKhiKhoa.Quyen);
        var dangNhap = await Client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest { TenDangNhap = "mgr.c1", MatKhau = MatKhau });
        Assert.Equal((HttpStatusCode)423, dangNhap.StatusCode);

        await DocDataAsync<EmployeeAccountResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/employees/{moi.MaNV}/unlock", AuthQuanLy), HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Get, "/api/v1/guests", auth));
        Assert.Equal(HttpStatusCode.OK, (await Client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest { TenDangNhap = "mgr.c1", MatKhau = MatKhau })).StatusCode);
    }


    [Fact]
    public async Task CapNhatPhanQuyen_GhiRoQuyenCapThemVaThuHoi()
    {
        await DangNhapCacVaiTroAsync();
        var quyen = (await LayAsync<List<PermissionDto>>("/api/v1/permissions", AuthQuanLy)).ToDictionary(x => x.TenQuyen, x => x.MaQuyen);
        var vaiTro = await DocDataAsync<RoleDto>(await GuiAsync(HttpMethod.Post, "/api/v1/roles", AuthQuanLy,
            new RoleRequest { TenVaiTro = "MGR_NHATKY", MoTa = "test", MaQuyen = new List<int> { quyen["XEM_PHONG"], quyen["XEM_BAO_CAO"] } }), HttpStatusCode.Created);
        await DocDataAsync<RoleDto>(await GuiAsync(HttpMethod.Put, $"/api/v1/roles/{vaiTro.MaVaiTro}", AuthQuanLy,
            new RoleRequest { TenVaiTro = "MGR_NHATKY", MoTa = "test", MaQuyen = new List<int> { quyen["XEM_PHONG"], quyen["DUYET_NGHIEP_VU"] }, LyDo = "Cấp quyền duyệt cho kiểm thử" }), HttpStatusCode.OK);

        var nhatKy = await NhatKyAsync("nhom=PHAN_QUYEN&q=MGR_NHATKY");
        var tao = Assert.Single(nhatKy, x => x.HanhDong == "TAO_VAI_TRO");
        Assert.Contains("XEM_BAO_CAO", tao.ChiTiet);
        var capNhat = Assert.Single(nhatKy, x => x.HanhDong == "CAP_NHAT_PHAN_QUYEN");
        Assert.Contains("capThem=[DUYET_NGHIEP_VU]", capNhat.ChiTiet);
        Assert.Contains("thuHoi=[XEM_BAO_CAO]", capNhat.ChiTiet);
        Assert.Equal("QUAN_LY", capNhat.VaiTro);
        Assert.Equal("quanly", capNhat.TaiKhoan);

        var maQuanLy = await MaVaiTroAsync("QUAN_LY");
        await DocLoiAsync(await GuiAsync(HttpMethod.Put, $"/api/v1/roles/{maQuanLy}", AuthQuanLy,
            new RoleRequest { TenVaiTro = "QUAN_LY", MaQuyen = new List<int> { quyen["DUYET_NGHIEP_VU"] } }), HttpStatusCode.BadRequest, "QUAN_LY_PHAI_CO_QUYEN_QUAN_TRI");
        await DocLoiAsync(await GuiAsync(HttpMethod.Put, $"/api/v1/roles/{await MaVaiTroAsync("KHACH_HANG")}", AuthQuanLy,
            new RoleRequest { TenVaiTro = "KHACH_HANG", MaQuyen = new List<int> { quyen["DUYET_NGHIEP_VU"] } }), HttpStatusCode.BadRequest, "KHACH_HANG_KHONG_CO_QUYEN_NHAN_VIEN");
    }


}
