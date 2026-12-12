using System.Text.Json.Serialization;
using HotelNoSQL.Api.Middlewares;

namespace HotelNoSQL.Api.DTOs.Stays;

public class AddStayServiceRequest
{
    public string MaDV { get; set; } = null!;
    public int SoLuong { get; set; } = 1;
}

public class StayServiceUsageDto
{
    public int MaChiTietDV { get; set; }
    public string MaPhieuNhan { get; set; } = null!;
    public string MaDV { get; set; } = null!;
    public string TenDV { get; set; } = null!;
    public string DonViTinh { get; set; } = null!;
    public int SoLuong { get; set; }
    public DateTime NgaySuDung { get; set; }


    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal ThanhTien { get; set; }

    public string? MaPhong { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal DonGia { get; set; }

    public string? NguoiGhi { get; set; }

    public string NguoiGhiHienThi { get; set; } = "";

    public bool CoTheHuy { get; set; } = true;
    public string? LyDoKhongHuy { get; set; }
}
