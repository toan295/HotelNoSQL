namespace HotelNoSQL.Web.Models.Booking;

public class BookingViewModel
{
    public string MaPhieuDat { get; set; } = null!;
    public string MaKhach { get; set; } = null!;
    public string HoTenKhach { get; set; } = null!;
    public string LoaiDatPhong { get; set; } = null!;
    public string TrangThai { get; set; } = null!;
    public DateTime NgayDat { get; set; }
    public DateOnly NgayDonDuKien { get; set; }
    public DateOnly NgayTraDuKien { get; set; }
    public decimal TienCoc { get; set; }
    public decimal TongTienDuKien { get; set; }
    public decimal TongKhuyenMai { get; set; }
    public int SoDem { get; set; }
    public int? SoKhach { get; set; }
    public int SoKhachVuotTieuChuan { get; set; }
    public decimal PhuThuDuKien { get; set; }

    public decimal SoTienHoanCoc { get; set; }
    public decimal TienCocGiuLai { get; set; }
    public List<HeldRoomViewModel> PhongDaGiu { get; set; } = new();
}

public class HeldRoomViewModel
{
    public string MaPhong { get; set; } = null!;
    public string MaLoai { get; set; } = null!;
    public string TenLoai { get; set; } = "";
    public string LoaiHienThi => string.IsNullOrWhiteSpace(TenLoai) ? MaLoai : TenLoai;
    public decimal DonGiaApDung { get; set; }
    public decimal ThanhTien { get; set; }
}
