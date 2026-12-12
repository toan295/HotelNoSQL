using HotelNoSQL.Domain.Enums;

namespace HotelNoSQL.Domain;

public class ChiTietPhieuNhan
{
    public string MaPhieuNhan { get; set; } = null!;
    public string MaPhong { get; set; } = null!;
    public DateOnly NgayNhan { get; set; }
    public DateOnly? NgayTra { get; set; }

    public DateOnly? NgayTraDuKien { get; set; }
    public int SoNguoi { get; set; }
    public decimal DonGia { get; set; }
    public decimal TienPhuThu { get; set; }

    public int? SoNguoiTieuChuanChot { get; set; }
    public decimal? PhuThuNguoiThemChot { get; set; }
    public TrangThaiChiTietPhieuNhan TrangThai { get; set; }

    public PhieuNhanPhong PhieuNhanPhong { get; set; } = null!;
    public Phong Phong { get; set; } = null!;
}
