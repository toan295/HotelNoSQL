namespace HotelNoSQL.Api.Services.Chatbot;

public sealed class LlmOptions
{
    public const string SectionName = "Chatbot:Llm";

    public bool Enabled { get; set; }

    public string BaseUrl { get; set; } = "http://localhost:11434/v1/";

    public string Model { get; set; } = "";

    public string[] FallbackModels { get; set; } = Array.Empty<string>();

    public IReadOnlyList<string> DanhSachModel()
        => new[] { Model }.Concat(FallbackModels ?? Array.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public string ApiKey { get; set; } = "";

    public int TimeoutSeconds { get; set; } = 25;
    public int MaxQuestionLength { get; set; } = 500;
    public int MaxOutputTokens { get; set; } = 400;
    public double Temperature { get; set; } = 0.2;

    public int CacheMinutes { get; set; } = 30;

    public int MaxCallsPerDay { get; set; } = 300;

    public int MaxCallsPerMinute { get; set; } = 12;

    public int FailuresBeforePause { get; set; } = 3;
    public int PauseMinutes { get; set; } = 2;

    public int QuotaPauseMinutes { get; set; } = 10;

    public int RatePerMinutePerIp { get; set; } = 8;
}
