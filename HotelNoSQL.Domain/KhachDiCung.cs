namespace HotelNoSQL.Domain;

public class KhachDiCung
{
    public int MaKhachDiCung { get; set; }
    public string MaPhieuDat { get; set; } = null!;
    public string HoTen { get; set; } = null!;
    public string? CCCD { get; set; }

    public string? MaPhong { get; set; }
    public DateTime NgayThem { get; set; }
    public string? NguoiThem { get; set; }

    public PhieuDatPhong PhieuDatPhong { get; set; } = null!;
}
