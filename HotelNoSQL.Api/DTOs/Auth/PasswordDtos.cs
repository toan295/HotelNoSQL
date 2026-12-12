using System.ComponentModel.DataAnnotations;

namespace HotelNoSQL.Api.DTOs.Auth;

public class ForgotPasswordRequest
{
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string Email { get; set; } = null!;

}

public class ForgotPasswordResultDto
{
    public string ThongBao { get; set; } = null!;
}

public class ResetPasswordRequest
{
    [StringLength(200, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string Token { get; set; } = null!;

    public string MatKhauMoi { get; set; } = null!;
}

public class VerifyResetCodeRequest
{
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string Email { get; set; } = null!;

    [StringLength(20, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string Ma { get; set; } = null!;
}

public class VerifyResetCodeResultDto
{
    public string Token { get; set; } = null!;
}

public class ChangePasswordRequest
{
    public string MatKhauCu { get; set; } = null!;
    public string MatKhauMoi { get; set; } = null!;
}
