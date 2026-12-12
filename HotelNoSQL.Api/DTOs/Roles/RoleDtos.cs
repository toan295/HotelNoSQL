using System.ComponentModel.DataAnnotations;

namespace HotelNoSQL.Api.DTOs.Roles;

public class PermissionDto
{
    public int MaQuyen { get; set; }
    public string TenQuyen { get; set; } = null!;
    public string? NhomChucNang { get; set; }
    public string? MoTa { get; set; }

    public string TenHienThi { get; set; } = "";
    public string NhomHienThi { get; set; } = "";

    public string MucNhayCam { get; set; } = "THUONG";
}

public class MyPermissionsDto
{
    public string VaiTro { get; set; } = null!;
    public List<string> Quyen { get; set; } = new();
}

public class RoleDto
{
    public int MaVaiTro { get; set; }
    public string TenVaiTro { get; set; } = null!;
    public string? MoTa { get; set; }
    public int SoNhanVien { get; set; }
    public List<PermissionDto> Quyen { get; set; } = new();

    public bool LaVaiTroHeThong { get; set; }
    public int SoQuyenNhayCam { get; set; }

    public List<string> NhanVienThuoc { get; set; } = new();

    public List<string> CapThemSoVoiMacDinh { get; set; } = new();
    public List<string> ThieuSoVoiMacDinh { get; set; } = new();

    public List<string> CanhBao { get; set; } = new();
}

public class RoleRequest
{
    public string TenVaiTro { get; set; } = null!;
    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? MoTa { get; set; }

    public List<int> MaQuyen { get; set; } = new();

    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? LyDo { get; set; }
}

public class RoleChangePreviewDto
{
    public int MaVaiTro { get; set; }
    public string TenVaiTro { get; set; } = null!;
    public bool KhongCoThayDoi { get; set; }
    public int SoNhanVienAnhHuong { get; set; }
    public List<string> NhanVienAnhHuong { get; set; } = new();
    public List<PermissionDto> CapThem { get; set; } = new();
    public List<PermissionDto> ThuHoi { get; set; } = new();
    public List<string> CapThemNhayCam { get; set; } = new();
    public List<string> ThuHoiNhayCam { get; set; } = new();
    public List<string> CanhBao { get; set; } = new();

    public bool NenCoLyDo { get; set; }

    public string? LoiChan { get; set; }
    public string TomTat { get; set; } = "";
}

public class RoleHistoryEntryDto
{
    public DateTime ThoiGian { get; set; }
    public string NguoiThucHien { get; set; } = "";
    public string HanhDong { get; set; } = "";
    public string MoTaHanhDong { get; set; } = "";
    public string? DoiTuong { get; set; }
    public string? ChiTiet { get; set; }
}

public class AccountActionRequest
{
    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? LyDo { get; set; }
}

public class EmployeeDto
{
    public string MaNV { get; set; } = null!;
    public string HoTen { get; set; } = null!;
    public string SoDT { get; set; } = null!;
    public string ChucVu { get; set; } = null!;
    public int MaVaiTro { get; set; }
    public string TenVaiTro { get; set; } = null!;
    public string? TenDangNhap { get; set; }
    public string? TrangThaiTaiKhoan { get; set; }

    public DateTime? LanDangNhapCuoi { get; set; }

    public int SoLanDangNhapSai { get; set; }

    public bool CoPhienDangNhap { get; set; }

    public DateTime? PhienHetHan { get; set; }
}

public class CreateEmployeeRequest
{
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string HoTen { get; set; } = null!;
    public string SoDT { get; set; } = null!;
    [StringLength(50, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string ChucVu { get; set; } = null!;
    public int MaVaiTro { get; set; }

    public string TenDangNhap { get; set; } = null!;

    public string MatKhau { get; set; } = null!;
}

public class UpdateEmployeeRequest
{
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string HoTen { get; set; } = null!;
    public string SoDT { get; set; } = null!;
    [StringLength(50, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string ChucVu { get; set; } = null!;
}

public class ChangeEmployeeRoleRequest
{
    public int MaVaiTro { get; set; }

    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? LyDo { get; set; }
}

public class ChangeEmployeeRoleResultDto
{
    public EmployeeDto NhanVien { get; set; } = null!;
    public string VaiTroCu { get; set; } = null!;
    public string GhiChu { get; set; } = null!;
}

public class ResetEmployeePasswordRequest
{
    public string? MatKhauMoi { get; set; }

    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? LyDo { get; set; }
}

public class EmployeeAccountResultDto
{
    public EmployeeDto NhanVien { get; set; } = null!;
    public string GhiChu { get; set; } = null!;

    public string? MatKhauTam { get; set; }
}
