using System.Net.Http.Json;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.RoomTypes;
using HotelNoSQL.Api.Services.Chatbot;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ChatbotDuLieuMoiTests : ManagerDeepBase
{
    public ChatbotDuLieuMoiTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private sealed class LlmGhi : ILlmClient
    {
        public string? HeThongCuoi;
        public int SoLanGoi;

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken, string? model = null)
        {
            Interlocked.Increment(ref SoLanGoi);
            HeThongCuoi = systemPrompt;
            return Task.FromResult<string?>("ok");
        }
    }

    private HttpClient TaoClientChatbot(LlmGhi llm) => Fixture.Factory.WithWebHostBuilder(b =>
    {
        b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Chatbot:Llm:Enabled"] = "true",
            ["Chatbot:Llm:Model"] = "mo-hinh-gia",
            ["Chatbot:Llm:RatePerMinutePerIp"] = "500",
            ["Chatbot:Llm:CacheMinutes"] = "30"
        }));
        b.ConfigureTestServices(s => { s.RemoveAll<ILlmClient>(); s.AddSingleton<ILlmClient>(llm); });
    }).CreateClient();

    private static async Task HoiAsync(HttpClient client, string cauHoi)
    {
        var res = await client.PostAsJsonAsync("/api/v1/chatbot/ask", new { cauHoi });
        Assert.True(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task BOT01_ThemSuaGiaDoiTenXoaLoaiPhong_ChatbotThayNgay()
    {
        await DangNhapCacVaiTroAsync();
        var llm = new LlmGhi();
        var bot = TaoClientChatbot(llm);
        const string cau = "Khách sạn có những loại phòng nào, giá bao nhiêu (kiểm thử dữ liệu mới)";

        await HoiAsync(bot, cau);
        Khang("BOT-01a", llm.HeThongCuoi is not null && !llm.HeThongCuoi.Contains("TL BOT Moi"), "tiền điều kiện: loại phòng thử chưa có");

        var loai = await DocDataAsync<RoomTypeDto>(await GuiAsync(HttpMethod.Post, "/api/v1/room-types", AuthQuanLy,
            new RoomTypeRequest { TenLoai = "TL BOT Moi", SoNguoiTieuChuan = 2, DonGia = 777_000m, PhuThu = 50_000m }), System.Net.HttpStatusCode.Created);
        await HoiAsync(bot, cau + " ");
        Khang("BOT-01b", llm.HeThongCuoi!.Contains("TL BOT Moi") && llm.HeThongCuoi.Contains("777.000"), "loại phòng mới + giá phải có trong dữ liệu chatbot ngay sau khi thêm");

        await DocDataAsync<RoomTypeDto>(await GuiAsync(HttpMethod.Put, $"/api/v1/room-types/{loai.MaLoai}", AuthQuanLy,
            new RoomTypeRequest { TenLoai = "TL BOT Doi Ten", SoNguoiTieuChuan = 2, DonGia = 888_000m, PhuThu = 50_000m }), System.Net.HttpStatusCode.OK);
        var truoc = llm.SoLanGoi;
        await HoiAsync(bot, cau + " ");
        Khang("BOT-01c", llm.SoLanGoi == truoc + 1, "dữ liệu đã đổi nên phải hỏi lại mô hình, không dùng câu trả lời nhớ từ trước");
        Khang("BOT-01d", llm.HeThongCuoi!.Contains("TL BOT Doi Ten") && llm.HeThongCuoi.Contains("888.000"), "tên và giá mới phải có trong dữ liệu chatbot");
        Khang("BOT-01e", !llm.HeThongCuoi.Contains("TL BOT Moi") && !llm.HeThongCuoi.Contains("777.000"), "tên và giá cũ không còn trong dữ liệu chatbot");

        Mong("BOT-01f xóa loại phòng", await ThuAsync(HttpMethod.Delete, $"/api/v1/room-types/{loai.MaLoai}", AuthQuanLy), System.Net.HttpStatusCode.NoContent);
        await HoiAsync(bot, cau + " ");
        Khang("BOT-01g", !llm.HeThongCuoi!.Contains("TL BOT Doi Ten"), "loại phòng đã xóa không còn trong dữ liệu chatbot");
        KetThuc();
    }

    [Fact]
    public async Task BOT02_ChatbotTuKhoa_DocDuLieuMoiNgay()
    {
        await DangNhapCacVaiTroAsync();
        var bot = Fixture.Factory.CreateClient();

        var loai = await DocDataAsync<RoomTypeDto>(await GuiAsync(HttpMethod.Post, "/api/v1/room-types", AuthQuanLy,
            new RoomTypeRequest { TenLoai = "TL BOT Tu Khoa", SoNguoiTieuChuan = 2, DonGia = 654_000m, PhuThu = 0m }), System.Net.HttpStatusCode.Created);
        var res = await bot.PostAsJsonAsync("/api/v1/chatbot/ask", new { cauHoi = "giá phòng" });
        var text = await res.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(text);
        var traLoi = doc.RootElement.GetProperty("data").GetProperty("cauTraLoi").GetString()!;
        Khang("BOT-02a", traLoi.Contains("TL BOT Tu Khoa") && traLoi.Contains("654.000"), "chatbot từ khóa phải liệt kê loại phòng vừa thêm với giá đúng");

        Mong("BOT-02b xóa", await ThuAsync(HttpMethod.Delete, $"/api/v1/room-types/{loai.MaLoai}", AuthQuanLy), System.Net.HttpStatusCode.NoContent);
        KetThuc();
    }
}
