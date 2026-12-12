namespace HotelNoSQL.Domain;

public class NhatKyThaoTac
{
    public long MaNhatKy { get; set; }
    public string MaTaiKhoan { get; set; } = null!;
    public string HanhDong { get; set; } = null!;
    public string? DoiTuongTacDong { get; set; }
    public DateTime ThoiGian { get; set; }
    public string? DiaChiIP { get; set; }
    public string? ChiTiet { get; set; }

    public string KetQua { get; set; } = "THANH_CONG";
    public string? MaLoi { get; set; }
    public string? ChuKy { get; set; }

    public TaiKhoan TaiKhoan { get; set; } = null!;
}
