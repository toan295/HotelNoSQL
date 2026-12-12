namespace HotelNoSQL.Domain;

public class ChiTietDichVu
{
    public string MaCTDV { get; set; } = null!;
    public string MaDV { get; set; } = null!;
    public string TieuDe { get; set; } = null!;
    public string NoiDung { get; set; } = null!;
    public int ThuTu { get; set; }
    public bool ConHienThi { get; set; } = true;

    public DichVu DichVu { get; set; } = null!;
}
