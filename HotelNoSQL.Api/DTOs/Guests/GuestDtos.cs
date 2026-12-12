using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using HotelNoSQL.Api.Middlewares;

namespace HotelNoSQL.Api.DTOs.Guests;

public class GuestRequest
{
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string HoTen { get; set; } = null!;
    public string SoDT { get; set; } = null!;
    [StringLength(20, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? CCCD { get; set; }
    public string? Email { get; set; }
    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? DiaChi { get; set; }
}

public class UpdateProfileRequest
{
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string HoTen { get; set; } = null!;
    public string SoDT { get; set; } = null!;
    public string? Email { get; set; }
    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? DiaChi { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? TruongKhac { get; set; }
}

public class GuestDto
{
    public string MaKhach { get; set; } = null!;
    public string HoTen { get; set; } = null!;
    public string SoDT { get; set; } = null!;
    public string? CCCD { get; set; }
    public string? Email { get; set; }

    public string? DiaChi { get; set; }

    public int SoLuotO { get; set; }
    public DateOnly? LanOCuoi { get; set; }
    public bool DangO { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TongChiTieu { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal ConNo { get; set; }
    public string LoaiKhach { get; set; } = "CA_NHAN";
}

public class GuestDuplicateDto
{
    public string MaKhach { get; set; } = null!;
    public string HoTen { get; set; } = null!;
    public string SoDT { get; set; } = null!;
    public string? CCCD { get; set; }
    public string Muc { get; set; } = null!;
    public List<string> LyDo { get; set; } = new();
}

public class GuestProfileChangeDto
{
    public DateTime ThoiGian { get; set; }
    public string NguoiThucHien { get; set; } = null!;
    public string HanhDong { get; set; } = null!;
    public string? ChiTiet { get; set; }
}

public class GuestStayHistoryDto
{
    public string? MaPhieuDat { get; set; }

    public string? MaPhieuNhan { get; set; }

    public string LoaiLuuTru { get; set; } = "DAT_TRUOC";

    public string? Phongs { get; set; }
    public string TrangThai { get; set; } = null!;
    public DateOnly NgayDonDuKien { get; set; }
    public DateOnly NgayTraDuKien { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TongTien { get; set; }

    public string? DanhSachPhong { get; set; }
    public DateTime? NgayNhanThucTe { get; set; }
    public DateOnly? NgayTraThucTe { get; set; }
    public string? NguonDat { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TienCoc { get; set; }
    public bool DaThuCoc { get; set; }
    public string? MaHoaDon { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TongHoaDon { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DaThanhToan { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal ConNo { get; set; }
}

public class GuestDetailDto : GuestDto
{
    public List<GuestStayHistoryDto> LichSuLuuTru { get; set; } = new();
    public List<GuestDuplicateDto> NghiTrung { get; set; } = new();
    public List<GuestProfileChangeDto> LichSuHoSo { get; set; } = new();
    public int SoLuotHuy { get; set; }
    public int SoLuotKhongDen { get; set; }
}
