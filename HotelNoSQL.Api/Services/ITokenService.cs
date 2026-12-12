using HotelNoSQL.Domain;

namespace HotelNoSQL.Api.Services;

public interface ITokenService
{
    string GenerateAccessToken(TaiKhoan taiKhoan, string vaiTro);
    string GenerateRefreshToken();
    int AccessTokenExpiryMinutes { get; }
    int RefreshTokenExpiryDays { get; }
}
