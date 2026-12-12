using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HotelNoSQL.Api.Middlewares;

namespace HotelNoSQL.Api.DTOs.Payments;

public class CreateTransferRequest
{
    public string LoaiThamChieu { get; set; } = null!;

    [StringLength(15, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string MaThamChieu { get; set; } = null!;

    [JsonConverter(typeof(NullableVndMoneyJsonConverter))]
    public decimal? SoTien { get; set; }
}

public class BankAccountDto
{
    public string TenNganHang { get; set; } = null!;
    public string SoTaiKhoan { get; set; } = null!;
    public string TenChuTaiKhoan { get; set; } = null!;
}

public class TransferDto
{
    public string MaGiaoDich { get; set; } = null!;
    public string LoaiThamChieu { get; set; } = null!;
    public string MaThamChieu { get; set; } = null!;
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal SoTien { get; set; }
    public string NoiDungChuyenKhoan { get; set; } = null!;
    public string TrangThai { get; set; } = null!;
    public DateTime NgayTao { get; set; }
    public DateTime HanThanhToan { get; set; }
    public DateTime? NgayThanhToan { get; set; }
    public string? MaGiaoDichNganHang { get; set; }

    public int SoGiayConLai { get; set; }

    public BankAccountDto NganHang { get; set; } = null!;

    public bool CheDoThuNghiem { get; set; }

    public bool DungTaiKhoanMau { get; set; }

    public string? QrPayload { get; set; }

    public string? QrPngBase64 { get; set; }
}

public class BankNotificationRequest
{
    [Required(ErrorMessage = "Thiếu maGiaoDichNganHang.")]
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string MaGiaoDichNganHang { get; set; } = null!;

    [Required(ErrorMessage = "Thiếu soTaiKhoanNhan.")]
    [StringLength(30, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string SoTaiKhoanNhan { get; set; } = null!;

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal SoTien { get; set; }

    [Required(ErrorMessage = "Thiếu noiDung.")]
    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string NoiDung { get; set; } = null!;

    public DateTime ThoiGian { get; set; }
}

public class BankNotificationResultDto
{
    public string KetQua { get; set; } = null!;
    public string ThongBao { get; set; } = null!;
    public string? MaGiaoDich { get; set; }
    public string MaGiaoDichNganHang { get; set; } = null!;
    public bool DaXuLyTruocDo { get; set; }
}

public class SePayWebhookRequest
{
    public long Id { get; set; }
    public string? Gateway { get; set; }
    public string? TransactionDate { get; set; }
    public string? AccountNumber { get; set; }
    public string? SubAccount { get; set; }
    public string? Code { get; set; }
    public string? Content { get; set; }

    public string? TransferType { get; set; }
    public string? Description { get; set; }
    public decimal TransferAmount { get; set; }
    public decimal Accumulated { get; set; }
    public string? ReferenceCode { get; set; }
}
