using HotelNoSQL.Domain.Enums;

namespace HotelNoSQL.Domain;

public class GiaoDichChuyenKhoan
{
    public string MaGiaoDich { get; set; } = null!;
    public LoaiThamChieuThanhToan LoaiThamChieu { get; set; }
    public string MaThamChieu { get; set; } = null!;
    public decimal SoTien { get; set; }

    public string NoiDungChuyenKhoan { get; set; } = null!;

    public TrangThaiGiaoDichChuyenKhoan TrangThai { get; set; } = TrangThaiGiaoDichChuyenKhoan.CHO_THANH_TOAN;
    public DateTime NgayTao { get; set; }
    public DateTime HanThanhToan { get; set; }
    public DateTime? NgayThanhToan { get; set; }

    public string? MaGiaoDichNganHang { get; set; }

    public string MaTaiKhoanTao { get; set; } = null!;

    public string? MaNVThuNgan { get; set; }

    public TaiKhoan TaiKhoanTao { get; set; } = null!;
    public NhanVien? NhanVienThuNgan { get; set; }
    public ICollection<ThongBaoNganHang> ThongBaoNganHangs { get; set; } = new List<ThongBaoNganHang>();
}
