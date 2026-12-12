namespace HotelNoSQL.Api.Services.Auth;

public class EmailOptions
{
    public const string SectionName = "Email";

    public SmtpOptions Smtp { get; set; } = new();

    public int[] RetryDelaysSeconds { get; set; } = [];
}

public class SmtpOptions
{
    public string? Host { get; set; }

    public int Port { get; set; } = 587;

    public string SecureMode { get; set; } = "StartTls";

    public string? User { get; set; }

    public string? Password { get; set; }

    public string? From { get; set; }

    public string FromName { get; set; } = "Dalat Hotel";

    public int TimeoutSeconds { get; set; } = 20;
}
