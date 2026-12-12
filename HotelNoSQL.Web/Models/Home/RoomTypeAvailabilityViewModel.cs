namespace HotelNoSQL.Web.Models.Home;

public class RoomTypeAvailabilityViewModel
{
    public string MaLoai { get; set; } = null!;
    public string TenLoai { get; set; } = null!;
    public int SoNguoiTieuChuan { get; set; }

    public int SucChuaToiDa { get; set; }
    public decimal DonGia { get; set; }
    public decimal PhuThu { get; set; }
    public int SoPhongTrong { get; set; }
}
