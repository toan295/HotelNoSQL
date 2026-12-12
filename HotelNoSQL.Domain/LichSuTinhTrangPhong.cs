using HotelNoSQL.Domain.Enums;

namespace HotelNoSQL.Domain;

public class LichSuTinhTrangPhong
{
    public long MaLichSu { get; set; }
    public string MaPhong { get; set; } = null!;
    public TinhTrangPhong TuTinhTrang { get; set; }
    public TinhTrangPhong DenTinhTrang { get; set; }
    public DateTime ThoiGian { get; set; }

    public string? MaTaiKhoan { get; set; }
    public string? LyDo { get; set; }

    public Phong Phong { get; set; } = null!;
}
