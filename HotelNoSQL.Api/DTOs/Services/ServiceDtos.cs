using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HotelNoSQL.Api.Middlewares;

namespace HotelNoSQL.Api.DTOs.Services;

public class ServiceRequest
{
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string TenDV { get; set; } = null!;

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal GiaDV { get; set; }

    [StringLength(20, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string DonViTinh { get; set; } = null!;

    public bool? HoatDong { get; set; }

    public string? LoaiDoanhThu { get; set; }
}

public class ServiceDto
{
    public string MaDV { get; set; } = null!;
    public string TenDV { get; set; } = null!;

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal GiaDV { get; set; }

    public string DonViTinh { get; set; } = null!;

    public bool HoatDong { get; set; } = true;

    public string LoaiDoanhThu { get; set; } = "DICH_VU";

    public List<ServiceDetailDto> ChiTiets { get; set; } = new();
}

public class ServiceDetailRequest
{
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string TieuDe { get; set; } = null!;

    [StringLength(500, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string NoiDung { get; set; } = null!;

    [Range(0, 1000, ErrorMessage = "{0} phải từ {1} đến {2}.")]
    public int ThuTu { get; set; }

    public bool ConHienThi { get; set; } = true;
}

public class ServiceDetailDto
{
    public string MaCTDV { get; set; } = null!;
    public string MaDV { get; set; } = null!;
    public string TieuDe { get; set; } = null!;
    public string NoiDung { get; set; } = null!;
    public int ThuTu { get; set; }
    public bool ConHienThi { get; set; }
}
