using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Invoices;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

public abstract class ManagerDeepBase : AccountantTestBase
{
    protected readonly List<string> Loi = new();

    protected ManagerDeepBase(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    protected sealed record KetQua(HttpStatusCode Status, string? Code, string Raw)
    {
        public JsonElement Json() => JsonDocument.Parse(Raw).RootElement;
        public JsonElement Data() => Json().GetProperty("data");
        public T? Doc<T>() => JsonSerializer.Deserialize<HotelNoSQL.Api.DTOs.Common.ApiResponse<T>>(Raw, JsonWeb)!.Data;
    }

    protected async Task<KetQua> ThuAsync(HttpMethod method, string url, AuthenticationHeaderValue? auth, object? body = null, string? raw = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (raw is not null) request.Content = new StringContent(raw, Encoding.UTF8, "application/json");
        else if (body is not null) request.Content = System.Net.Http.Json.JsonContent.Create(body);
        request.Headers.Authorization = auth;
        var response = await Client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        string? code = null;
        try
        {
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.Object
                && e.TryGetProperty("code", out var c)) code = c.GetString();
        }
        catch (JsonException) {  }
        return new KetQua(response.StatusCode, code, text);
    }

    protected KetQua Mong(string kichBan, KetQua kq, HttpStatusCode status, string? code = null)
    {
        if (kq.Status != status || (code is not null && kq.Code != code))
            Loi.Add($"[{kichBan}] mong {(int)status}{(code is null ? "" : " " + code)} nhận {(int)kq.Status} {kq.Code}: {Cat(kq.Raw)}");
        return kq;
    }

    protected KetQua MongLoi4xx(string kichBan, KetQua kq)
    {
        if ((int)kq.Status < 400 || (int)kq.Status >= 500)
            Loi.Add($"[{kichBan}] mong lỗi 4xx nhận {(int)kq.Status}: {Cat(kq.Raw)}");
        return kq;
    }

    protected void Khang(string kichBan, bool dung, string moTa)
    {
        if (!dung) Loi.Add($"[{kichBan}] {moTa}");
    }

    protected void KhangBang<T>(string kichBan, T mong, T thucTe, string? moTa = null)
    {
        if (!EqualityComparer<T>.Default.Equals(mong, thucTe))
            Loi.Add($"[{kichBan}] {moTa ?? "giá trị"}: mong {mong} nhận {thucTe}");
    }

    protected void KetThuc()
        => Assert.True(Loi.Count == 0, $"{Loi.Count} kịch bản lệch:{Environment.NewLine}{string.Join(Environment.NewLine, Loi)}");

    protected static string Cat(string s, int n = 320) => s.Length <= n ? s : s[..n] + "…";

    protected async Task<InvoiceDto> HoaDonAsync(string maHD) => await LayAsync<InvoiceDto>($"/api/v1/invoices/{maHD}", AuthQuanLy);

    protected async Task<string> TaoKhachDangNhapAsync(string soDT, string matKhau = "KhachDeep@2026")
    {
        var kq = await Client.PostAsync("/api/v1/auth/register", System.Net.Http.Json.JsonContent.Create(
            new HotelNoSQL.Api.DTOs.Auth.RegisterRequest { HoTen = $"Khách Deep {soDT}", SoDT = soDT, Email = $"{soDT}@deep.test", MatKhau = matKhau }));
        Assert.Equal(HttpStatusCode.Created, kq.StatusCode);
        return soDT;
    }

    protected async Task<(string MaNV, string TenDN)> TaoNhanVienAsync(string tenVaiTro, string tenDN, string soDT)
    {
        var vaiTros = await LayAsync<List<HotelNoSQL.Api.DTOs.Roles.RoleDto>>("/api/v1/roles", AuthQuanLy);
        var maVaiTro = vaiTros.Single(x => x.TenVaiTro == tenVaiTro).MaVaiTro;
        var nv = await DocDataAsync<HotelNoSQL.Api.DTOs.Roles.EmployeeDto>(await GuiAsync(HttpMethod.Post, "/api/v1/employees", AuthQuanLy,
            new HotelNoSQL.Api.DTOs.Roles.CreateEmployeeRequest { HoTen = $"NV Deep {tenDN}", SoDT = soDT, ChucVu = "Thử nghiệm", MaVaiTro = maVaiTro, TenDangNhap = tenDN, MatKhau = "DeepTest@2026" }),
            HttpStatusCode.Created);
        return (nv.MaNV, tenDN);
    }
}
