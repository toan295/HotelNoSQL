using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace HotelNoSQL.Clients.SystemTests;

public sealed class TrinhDuyetWeb : IDisposable
{
    private static readonly Regex TokenRegex = new(
        "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"|value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"",
        RegexOptions.Compiled);

    private readonly HttpClient _client;

    public TrinhDuyetWeb(HttpClient client) => _client = client;

    public sealed record Trang(HttpStatusCode Status, string Html, string? ChuyenHuongToi)
    {
        public string HtmlGoc { get; init; } = "";
    }

    public async Task<Trang> MoAsync(string url)
    {
        using var response = await _client.GetAsync(url);
        return await DocAsync(response);
    }

    public async Task<Trang> GuiFormAsync(string trangCoForm, string action, Dictionary<string, string> truong)
    {
        var form = await MoAsync(trangCoForm);
        Assert.True(form.Status == HttpStatusCode.OK, $"Không mở được trang form {trangCoForm}: {(int)form.Status} → {form.ChuyenHuongToi}");
        var m = TokenRegex.Match(form.HtmlGoc);
        Assert.True(m.Success, $"Trang {trangCoForm} không có __RequestVerificationToken");
        var token = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;

        var duLieu = new Dictionary<string, string>(truong) { ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token) };
        using var response = await _client.PostAsync(action, new FormUrlEncodedContent(duLieu));
        return await DocAsync(response);
    }

    public async Task<Trang> TheoChuyenHuongAsync(Trang trang)
    {
        var hienTai = trang;
        for (var i = 0; i < 5 && hienTai.ChuyenHuongToi is not null; i++)
            hienTai = await MoAsync(hienTai.ChuyenHuongToi);
        return hienTai;
    }

    private static async Task<Trang> DocAsync(HttpResponseMessage response)
    {
        var html = await response.Content.ReadAsStringAsync();
        var location = response.Headers.Location?.ToString();
        return new Trang(response.StatusCode, WebUtility.HtmlDecode(html), location) { HtmlGoc = html };
    }

    public void Dispose() => _client.Dispose();
}
