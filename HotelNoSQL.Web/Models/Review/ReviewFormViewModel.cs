using System.ComponentModel.DataAnnotations;

namespace HotelNoSQL.Web.Models.Review;

public class ReviewFormViewModel
{
    public string? Id { get; set; }                     // có khi sửa
    public string MaPhieu { get; set; } = "";
    public string MaPhong { get; set; } = "";
    public string TenLoai { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng chọn số sao (1–5).")]
    [Range(1, 5, ErrorMessage = "Số sao phải từ 1 đến 5.")]
    public int? Rating { get; set; }

    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")] public int? SachSe { get; set; }
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")] public int? ViTri { get; set; }
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")] public int? PhucVu { get; set; }
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")] public int? DangGiaTien { get; set; }

    [StringLength(1000, ErrorMessage = "Nhận xét tối đa 1000 ký tự.")]
    public string? NhanXet { get; set; }

    public bool CoTieuChi => SachSe is not null || ViTri is not null || PhucVu is not null || DangGiaTien is not null;

    /// <summary>Đặt khi API trả 409 DANH_GIA_DA_TON_TAI để view hiện liên kết "Xem đánh giá của tôi".</summary>
    public bool DaTonTai { get; set; }
}
