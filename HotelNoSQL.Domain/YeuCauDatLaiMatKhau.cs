namespace HotelNoSQL.Domain;

public class YeuCauDatLaiMatKhau
{
    public int MaYeuCau { get; set; }
    public string TenDN { get; set; } = null!;
    public string TokenHash { get; set; } = null!;
    public DateTime NgayTao { get; set; }
    public DateTime HanDung { get; set; }
    public DateTime? NgaySuDung { get; set; }
    public string? DiaChiIP { get; set; }

    public string? MaXacNhanHash { get; set; }

    public int SoLanNhapMa { get; set; }

    public TaiKhoan TaiKhoan { get; set; } = null!;
}
