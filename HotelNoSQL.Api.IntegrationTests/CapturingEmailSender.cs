using System.Collections.Concurrent;
using HotelNoSQL.Api.Services.Auth;

namespace HotelNoSQL.Api.IntegrationTests;

public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _daGui = new();

    public bool IsConfigured { get; set; } = true;

    public int SoLanLoiTamThoi { get; set; }

    public int SoLanGoi { get; private set; }

    public IReadOnlyCollection<EmailMessage> DaGui => _daGui.ToArray();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        SoLanGoi++;
        if (SoLanLoiTamThoi > 0)
        {
            SoLanLoiTamThoi--;
            throw new IOException("Lỗi mạng giả lập");
        }

        _daGui.Enqueue(message);
        return Task.CompletedTask;
    }

    public async Task<EmailMessage?> ChoThuAsync(string den, string? tieuDeChua = null, int timeoutMs = 8000, int boQuaDauTien = 0)
    {
        var han = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < han)
        {
            var khop = _daGui.Where(m => string.Equals(m.To, den, StringComparison.OrdinalIgnoreCase)
                                         && (tieuDeChua is null || m.Subject.Contains(tieuDeChua, StringComparison.OrdinalIgnoreCase)))
                .Skip(boQuaDauTien).FirstOrDefault();
            if (khop is not null) return khop;
            await Task.Delay(50);
        }
        return null;
    }

    public int Dem(string den, string? tieuDeChua = null)
        => _daGui.Count(m => string.Equals(m.To, den, StringComparison.OrdinalIgnoreCase)
                             && (tieuDeChua is null || m.Subject.Contains(tieuDeChua, StringComparison.OrdinalIgnoreCase)));
}
