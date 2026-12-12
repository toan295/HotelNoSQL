using HotelNoSQL.Domain.Enums;

namespace HotelNoSQL.Domain;

public class PhieuDatPhong
{
    public string MaPhieuDat { get; set; } = null!;
    public string MaKhach { get; set; } = null!;
    public DateTime NgayDat { get; set; }
    public DateOnly NgayDonDuKien { get; set; }
    public DateOnly NgayTraDuKien { get; set; }
    public decimal TienCoc { get; set; }
    public int? SoKhach { get; set; }
    public DateTime? NgayNhanCoc { get; set; }
    public HinhThucThanhToan? HinhThucCoc { get; set; }
    public string? NguoiNhanCoc { get; set; }
    public TrangThaiPhieuDat TrangThai { get; set; }
    public LoaiDatPhong LoaiDatPhong { get; set; }

    public NguonDatPhong NguonDat { get; set; } = NguonDatPhong.QUAY_LE_TAN;

    public DateTime? NgayHuy { get; set; }
    public string? LyDoHuy { get; set; }

    public string? HuyBoi { get; set; }

    public decimal SoTienHoanCoc { get; set; }

    public decimal TienCocGiuLai { get; set; }

    public Khach Khach { get; set; } = null!;
    public ICollection<ChiTietPhieuDat> ChiTietPhieuDats { get; set; } = new List<ChiTietPhieuDat>();
    public ICollection<ChiTietKhuyenMai> ChiTietKhuyenMais { get; set; } = new List<ChiTietKhuyenMai>();
    public PhieuNhanPhong? PhieuNhanPhong { get; set; }
    public ICollection<KhachDiCung> KhachDiCungs { get; set; } = new List<KhachDiCung>();
}
