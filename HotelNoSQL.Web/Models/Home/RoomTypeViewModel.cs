namespace HotelNoSQL.Web.Models.Home;

public class RoomTypeViewModel
{
    public string MaLoai { get; set; } = null!;
    public string TenLoai { get; set; } = null!;
    public int SoNguoiTieuChuan { get; set; }
    public decimal DonGia { get; set; }
    public decimal PhuThu { get; set; }
}
