namespace HotelNoSQL.Api.Services.Auth;

public class AuthOptions
{
    public const string SectionName = "Auth";

    public int ResetCodeMinutes { get; set; } = 10;

    public int MaxCodeAttempts { get; set; } = 5;

    public int ResetTokenMinutes { get; set; } = 30;

    public int MaxResetRequestsPerHour { get; set; } = 5;

    public int ForgotPasswordMaxPerIp { get; set; } = 15;

    public int ForgotPasswordWindowMinutes { get; set; } = 15;

    public int LoginMaxPerIp { get; set; } = 60;

    public int LoginWindowMinutes { get; set; } = 5;

    public int RegisterMaxPerIp { get; set; } = 10;

    public int RegisterWindowMinutes { get; set; } = 10;

    public string[] TrustedProxies { get; set; } = [];
}
