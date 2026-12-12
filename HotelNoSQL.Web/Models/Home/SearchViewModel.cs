namespace HotelNoSQL.Web.Models.Home;

public class SearchViewModel
{
    public DateOnly? NgayNhan { get; set; }
    public DateOnly? NgayTra { get; set; }
    public int SoKhach { get; set; } = 1;

    public bool DaLocTheoNgay { get; set; }

    public bool ThieuNgay { get; set; }

    public string? ThongBaoLoi { get; set; }

    // Tìm theo từ khóa (Elasticsearch)
    public string? Q { get; set; }
    public long? MinPrice { get; set; }
    public long? MaxPrice { get; set; }
    public List<string> Amenities { get; set; } = new();
    public bool DaLocTheoTuKhoa { get; set; }
    public string? Engine { get; set; }
    public bool HienNhanEngine { get; set; }

    public List<RoomTypeAvailabilityViewModel> DanhSachLoaiPhong { get; set; } = new();
}
