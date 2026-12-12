using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HotelNoSQL.Api.Middlewares;

namespace HotelNoSQL.Api.DTOs.Invoices;

public class PaymentRequest
{
    public string HinhThucThanhToan { get; set; } = null!;

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal SoTien { get; set; }

    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? MaGiaoDich { get; set; }
}

public class InvoiceLineDto
{
    public string LoaiKhoanMuc { get; set; } = null!;
    public string MoTa { get; set; } = null!;
    public int SoLuong { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DonGia { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal ThanhTien { get; set; }
}

public class PaymentDto
{
    public int MaThanhToan { get; set; }
    public string HinhThucThanhToan { get; set; } = null!;
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal SoTien { get; set; }
    public DateTime ThoiGianThanhToan { get; set; }
    public string MaTaiKhoanThuNgan { get; set; } = null!;
    public string? MaGiaoDich { get; set; }
}

public class InvoiceDto
{
    public string MaHD { get; set; } = null!;
    public string MaPhieuNhan { get; set; } = null!;
    public string? MaKhach { get; set; }
    public string? HoTenKhach { get; set; }
    public string MaNV { get; set; } = null!;
    public DateTime NgayLap { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TienPhong { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TienDV { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal PhuThu { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TienDaCoc { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TienKhuyenMai { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TongTien { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DaThanhToan { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal ConNo { get; set; }
    public string HinhThucThanhToan { get; set; } = null!;
    public string TrangThaiThanhToan { get; set; } = null!;
    public List<InvoiceLineDto> ChiTietHoaDon { get; set; } = new();
    public List<PaymentDto> ChiTietThanhToan { get; set; } = new();
}

public class InvoiceSummaryDto
{
    public string MaHD { get; set; } = null!;
    public string MaPhieuNhan { get; set; } = null!;
    public string? HoTenKhach { get; set; }
    public DateTime NgayLap { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TongTien { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DaThanhToan { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal ConNo { get; set; }
    public string TrangThaiThanhToan { get; set; } = null!;

    public string? MaPhieuDat { get; set; }
    public string? DanhSachPhong { get; set; }
    public DateTime? LanThuCuoi { get; set; }
    public string? HinhThucThuCuoi { get; set; }
    public bool QuaHan { get; set; }
    public int SoNgayQuaHan { get; set; }
    public bool ThuThua { get; set; }
}

public class InvoiceListQuery
{
    public string? TrangThai { get; set; }
    [StringLength(200, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? Q { get; set; }
    public DateOnly? TuNgay { get; set; }
    public DateOnly? DenNgay { get; set; }
    public bool? QuaHan { get; set; }
    public string? SapXep { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
