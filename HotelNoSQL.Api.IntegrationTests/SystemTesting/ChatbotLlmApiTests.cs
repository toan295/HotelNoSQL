using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HotelNoSQL.Api.Services.Chatbot;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ChatbotLlmApiTests
{
    private readonly IntegrationTestFixture _fixture;

    public ChatbotLlmApiTests(IntegrationTestFixture fixture) => _fixture = fixture;

    private sealed class LlmGia : ILlmClient
    {
        public int SoLanGoi;
        public string? HeThongCuoi;
        public Func<string?> TraVe { get; set; } = () => "Trả lời từ mô hình giả.";

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken, string? model = null)
        {
            Interlocked.Increment(ref SoLanGoi);
            HeThongCuoi = systemPrompt;
            return Task.FromResult(TraVe());
        }
    }

    private HttpClient TaoClient(LlmGia llm, Dictionary<string, string?> cauHinh)
    {
        var factory = _fixture.Factory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(cauHinh));
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<ILlmClient>();
                s.AddSingleton<ILlmClient>(llm);
            });
        });
        return factory.CreateClient();
    }

    private static Dictionary<string, string?> BatLlm(int rate = 50) => new()
    {
        ["Chatbot:Llm:Enabled"] = "true",
        ["Chatbot:Llm:Model"] = "mo-hinh-gia",
        ["Chatbot:Llm:RatePerMinutePerIp"] = rate.ToString()
    };

    private static async Task<(HttpStatusCode Status, string? TraLoi, string? Ma)> HoiAsync(HttpClient client, string cauHoi)
    {
        var res = await client.PostAsJsonAsync("/api/v1/chatbot/ask", new { cauHoi });
        var text = await res.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(text.Length == 0 ? "{}" : text);
        string? traLoi = null, ma = null;
        if (doc.RootElement.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Object && d.TryGetProperty("cauTraLoi", out var t)) traLoi = t.GetString();
        if (doc.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.Object && e.TryGetProperty("code", out var c)) ma = c.GetString();
        return (res.StatusCode, traLoi, ma);
    }

    [Fact]
    public async Task MacDinh_TatLlm_ChatbotTuKhoaVanTraLoi_KhongCanMoHinh()
    {
        var llm = new LlmGia();
        var client = TaoClient(llm, new());

        var (status, traLoi, _) = await HoiAsync(client, "Cho tôi hỏi về chính sách hủy phòng");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.False(string.IsNullOrWhiteSpace(traLoi));
        Assert.Equal(0, llm.SoLanGoi);
    }

    [Fact]
    public async Task BatLlm_TraLoiTuMoHinh_LoiNhacChuaDuLieuThatCuaKhachSan()
    {
        var llm = new LlmGia();
        var client = TaoClient(llm, BatLlm());

        var (status, traLoi, _) = await HoiAsync(client, "Phòng nào rẻ nhất? (kiểm thử LLM 1)");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Trả lời từ mô hình giả.", traLoi);
        Assert.Equal(1, llm.SoLanGoi);
        Assert.Contains("LOẠI PHÒNG", llm.HeThongCuoi);
        Assert.Contains("Standard", llm.HeThongCuoi);
        Assert.Contains("1900 0001", llm.HeThongCuoi);
    }

    [Fact]
    public async Task BatLlm_MoHinhLoi_VanTraLoiBangChatbotTuKhoa()
    {
        var llm = new LlmGia { TraVe = () => throw new HttpRequestException("mô hình không chạy") };
        var client = TaoClient(llm, BatLlm());

        var (status, traLoi, _) = await HoiAsync(client, "Cho tôi hỏi về chính sách hủy phòng (kiểm thử LLM 2)");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("hủy", traLoi!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BatLlm_QuaGioiHanLuotMoiPhutCuaMotIp_Tra429()
    {
        var llm = new LlmGia();
        var client = TaoClient(llm, BatLlm(rate: 2));

        var a = await HoiAsync(client, "Câu thử giới hạn 1");
        var b = await HoiAsync(client, "Câu thử giới hạn 2");
        var c = await HoiAsync(client, "Câu thử giới hạn 3");

        Assert.Equal(HttpStatusCode.OK, a.Status);
        Assert.Equal(HttpStatusCode.OK, b.Status);
        Assert.Equal(HttpStatusCode.TooManyRequests, c.Status);
        Assert.Equal("QUA_NHIEU_YEU_CAU", c.Ma);
        Assert.Equal(2, llm.SoLanGoi);
    }

    [Fact]
    public async Task CauHoiQuaDai_Bi400_KhongTonLuotMoHinh()
    {
        var llm = new LlmGia();
        var client = TaoClient(llm, BatLlm());

        var (status, _, _) = await HoiAsync(client, new string('a', 1001));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal(0, llm.SoLanGoi);
    }
    [Fact]
    public async Task GoiYMacDinh_LayDuocKhongCanDangNhap_VaKhopNguonGoiYCuaChatbot()
    {
        var client = TaoClient(new LlmGia(), new());

        var res = await client.GetAsync("/api/v1/chatbot/suggestions");
        var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var ds = doc.RootElement.GetProperty("data").EnumerateArray().Select(x => x.GetString()).ToList();

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(ChatbotGoiY.MacDinh, ds);
    }

    [Fact]
    public async Task TatLlm_MoiGoiYTraCauTraLoiThat_VaCauKhongHieuTraKemDanhSachGoiY()
    {
        var client = TaoClient(new LlmGia(), new());

        foreach (var goiY in ChatbotGoiY.MacDinh)
        {
            var (status, traLoi, _) = await HoiAsync(client, goiY);
            Assert.Equal(HttpStatusCode.OK, status);
            Assert.False(string.IsNullOrWhiteSpace(traLoi), goiY);
            Assert.DoesNotContain("chưa hiểu rõ", traLoi!);
        }

        var res = await client.PostAsJsonAsync("/api/v1/chatbot/ask", new { cauHoi = "zzz qqq xyz" });
        var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var goiYTraVe = doc.RootElement.GetProperty("data").GetProperty("goiY").EnumerateArray().Select(x => x.GetString()).ToList();
        Assert.Equal(ChatbotGoiY.MacDinh, goiYTraVe);
    }
}
