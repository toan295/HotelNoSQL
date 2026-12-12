using HotelNoSQL.Domain.Enums;

namespace HotelNoSQL.Domain;

public class LichSuSaoLuu
{
    public int MaLichSu { get; set; }
    public LoaiThaoTacSaoLuu LoaiThaoTac { get; set; }
    public DateTime ThoiGianThucHien { get; set; }
    public string MaTaiKhoan { get; set; } = null!;
    public string? DuongDanFile { get; set; }
    public KetQuaSaoLuu KetQua { get; set; }
    public string? GhiChu { get; set; }

    public string? TenCSDL { get; set; }
    public long? KichThuocBytes { get; set; }
    public int? ThoiLuongMs { get; set; }
    public string? NguonKichHoat { get; set; }
    public string? LyDo { get; set; }
    public int? MaBanNguon { get; set; }
    public bool? DaKiemTraHopLe { get; set; }
    public string? ThongBaoLoi { get; set; }

    public TaiKhoan TaiKhoan { get; set; } = null!;
}
