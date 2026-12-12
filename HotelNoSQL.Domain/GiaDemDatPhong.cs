namespace HotelNoSQL.Domain;

public class GiaDemDatPhong
{
    public string MaPhieuDat { get; set; } = null!;
    public string MaPhong { get; set; } = null!;
    public DateOnly Dem { get; set; }

    public decimal GiaCoBan { get; set; }
    public decimal Gia { get; set; }


    public ChiTietPhieuDat ChiTietPhieuDat { get; set; } = null!;
}
