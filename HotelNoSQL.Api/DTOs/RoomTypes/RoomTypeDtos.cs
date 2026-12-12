using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HotelNoSQL.Api.Middlewares;

namespace HotelNoSQL.Api.DTOs.RoomTypes;

public class RoomTypeRequest
{
    [StringLength(50, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string TenLoai { get; set; } = null!;
    public int SoNguoiTieuChuan { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal DonGia { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal PhuThu { get; set; }

    public decimal? DienTich { get; set; }
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")] public string? LoaiGiuong { get; set; }
    [StringLength(500, ErrorMessage = "{0} tối đa {1} ký tự.")] public string? TienNghi { get; set; }
    [StringLength(1000, ErrorMessage = "{0} tối đa {1} ký tự.")] public string? MoTa { get; set; }
}

public class RoomTypeDto
{
    public string MaLoai { get; set; } = null!;
    public string TenLoai { get; set; } = null!;
    public int SoNguoiTieuChuan { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal DonGia { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal PhuThu { get; set; }

    public decimal? DienTich { get; set; }
    public string? LoaiGiuong { get; set; }
    public string? TienNghi { get; set; }
    public string? MoTa { get; set; }
}

public class RoomTypeCatalogDto : RoomTypeDto
{
    public int SoPhong { get; set; }
    public int SoPhongBaoTri { get; set; }
    public int SoPhongCoKhach { get; set; }
    public int SoDatPhongTuongLai { get; set; }
    public bool CoTheXoa { get; set; }
    public string? LyDoKhongXoa { get; set; }
}

public class RoomTypeAvailabilityDto
{
    public string MaLoai { get; set; } = null!;
    public string TenLoai { get; set; } = null!;
    public int SoNguoiTieuChuan { get; set; }

    public int SucChuaToiDa { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal DonGia { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal DonGiaCoBan { get; set; }

    public int SoDem { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TongTienDuKien { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal PhuThu { get; set; }

    public int SoPhongTrong { get; set; }
}
