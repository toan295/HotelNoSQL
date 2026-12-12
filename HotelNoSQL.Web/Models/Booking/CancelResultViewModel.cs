namespace HotelNoSQL.Web.Models.Booking;

public class CancelResultViewModel
{
    public string MaPhieuDat { get; set; } = null!;
    public string TrangThai { get; set; } = null!;
    public bool HoanCoc { get; set; }
    public bool DaThuCoc { get; set; }
    public bool GhiDeChinhSach { get; set; }
    public int SoNgayConLai { get; set; }
    public decimal SoTienHoan { get; set; }
}
