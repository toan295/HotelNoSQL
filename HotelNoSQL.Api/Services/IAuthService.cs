using HotelNoSQL.Api.DTOs.Auth;

namespace HotelNoSQL.Api.Services;

public interface IAuthService
{
    Task<RegisterResultDto> RegisterAsync(RegisterRequest request);
    Task<LoginResultDto> LoginAsync(LoginRequest request);
    Task<RefreshResultDto> RefreshAsync(RefreshRequest request);
    Task LogoutAsync(string tenDangNhap);
}
