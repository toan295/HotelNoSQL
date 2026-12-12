using System.ComponentModel.DataAnnotations;
using HotelNoSQL.Web.Models.Home;

namespace HotelNoSQL.Web.Models.Booking;

public class BookGroupViewModel
{
    [Required(ErrorMessage = "Vui lòng chọn ngày nhận phòng.")]
    [Display(Name = "Ngày nhận phòng")]
    [DataType(DataType.Date)]
    public DateOnly? NgayNhan { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn ngày trả phòng.")]
    [Display(Name = "Ngày trả phòng")]
    [DataType(DataType.Date)]
    public DateOnly? NgayTra { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập số khách.")]
    [Range(1, 200, ErrorMessage = "Số khách phải từ 1 đến 200.")]
    [Display(Name = "Tổng số khách của đoàn")]
    public int? SoKhach { get; set; } = 1;

    public List<BookGroupRoomLineViewModel> PhongCanDat { get; set; } = new();

    public List<RoomTypeViewModel> DanhSachLoaiPhong { get; set; } = new();
}

public class BookGroupRoomLineViewModel
{
    public string? MaLoai { get; set; }

    [Range(1, 50, ErrorMessage = "Số lượng phòng phải từ 1 đến 50.")]
    public int SoLuong { get; set; } = 1;
}
