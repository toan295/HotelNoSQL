namespace HotelNoSQL.Domain;

public class CoSoVatChat
{
    public string MaSo { get; set; } = null!;
    public string Ten { get; set; } = null!;
    public int SoLuong { get; set; } = 1;
    public string TinhTrang { get; set; } = null!;
    public string? MaPhong { get; set; }

    public string? GhiChu { get; set; }
    public DateTime? TinhTrangTuLuc { get; set; }
    public string? LyDoTinhTrang { get; set; }
    public DateTime? NgayTao { get; set; }
    public DateTime? CapNhatLuc { get; set; }
    public string? NguoiCapNhat { get; set; }

    public Phong? Phong { get; set; }
}
