using System.ComponentModel.DataAnnotations;

namespace HotelNoSQL.Web.Models.Account;

public class ProfileViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [Display(Name = "Họ tên")]
    public string HoTen { get; set; } = null!;

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
    [Display(Name = "Số điện thoại")]
    public string SoDT { get; set; } = null!;

    [Display(Name = "Email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    public string? Email { get; set; }

    [Display(Name = "Địa chỉ")]
    public string? DiaChi { get; set; }

    public string? CCCD { get; set; }
}

public class ProfileApiModel
{
    public string MaKhach { get; set; } = null!;
    public string HoTen { get; set; } = null!;
    public string SoDT { get; set; } = null!;
    public string? CCCD { get; set; }
    public string? Email { get; set; }
    public string? DiaChi { get; set; }
}
