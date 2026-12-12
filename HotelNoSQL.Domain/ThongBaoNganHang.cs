using HotelNoSQL.Domain.Enums;

namespace HotelNoSQL.Domain;

public class ThongBaoNganHang
{
    public int MaThongBao { get; set; }
    public string MaGiaoDichNganHang { get; set; } = null!;
    public string SoTaiKhoanNhan { get; set; } = null!;
    public decimal SoTien { get; set; }
    public string NoiDung { get; set; } = null!;
    public DateTime ThoiGianNganHang { get; set; }
    public DateTime ThoiGianNhan { get; set; }
    public KetQuaDoiSoatNganHang KetQua { get; set; }
    public string? MaGiaoDich { get; set; }
    public string? GhiChu { get; set; }
    public TrangThaiXuLyDoiSoat TrangThaiXuLy { get; set; } = TrangThaiXuLyDoiSoat.KHONG_CAN;
    public string? NguoiXuLy { get; set; }
    public DateTime? NgayXuLy { get; set; }
    public string? HuongXuLy { get; set; }
    public string? GhiChuXuLy { get; set; }

    public GiaoDichChuyenKhoan? GiaoDich { get; set; }
}
