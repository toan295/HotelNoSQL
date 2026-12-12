using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using HotelNoSQL.Api.DTOs.Roles;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

public abstract class ManagerDeep3Base : ManagerDeepBase
{
    private static int _seq;

    protected ManagerDeep3Base(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    protected static int Seq() => Interlocked.Increment(ref _seq);

    protected static string TenPhong() => $"D3R{Seq():000}";

    protected static string TenDuyNhat(string tienTo) => $"{tienTo} {Seq()}";

    protected static string D(DateOnly d) => d.ToString("yyyy-MM-dd");

    protected static string KhoangHomNay(int lui = 0, int toi = 0) => $"from={D(HomNay.AddDays(-lui))}&to={D(HomNay.AddDays(toi))}";

    protected Task<KetQua> GetAsync(string url, AuthenticationHeaderValue? auth) => ThuAsync(HttpMethod.Get, url, auth);

    protected async Task<AuthenticationHeaderValue> DangNhapKhachAsync(string soDT)
    {
        await TaoKhachDangNhapAsync(soDT);
        return await DangNhapAsync(soDT, "KhachDeep@2026");
    }

    protected void Khong5xx(string kichBan, KetQua kq)
    {
        if ((int)kq.Status >= 500) Loi.Add($"[{kichBan}] lỗi máy chủ {(int)kq.Status} {kq.Code}: {Cat(kq.Raw)}");
    }

    protected async Task MaTranAsync(string kichBan, HttpMethod method, string url, object? body, params (string Ten, AuthenticationHeaderValue? Auth, HttpStatusCode Mong)[] dong)
    {
        foreach (var (ten, auth, mong) in dong)
            Mong($"{kichBan} · {ten}", await ThuAsync(method, url, auth, body), mong);
    }

    protected (string, AuthenticationHeaderValue?, HttpStatusCode)[] ChiQuanLy(AuthenticationHeaderValue? khach, HttpStatusCode quanLy = HttpStatusCode.OK) => new[]
    {
        ("Lễ tân", (AuthenticationHeaderValue?)AuthLeTan, HttpStatusCode.Forbidden), ("Kế toán", AuthKeToan, HttpStatusCode.Forbidden),
        ("Khách hàng", khach, HttpStatusCode.Forbidden),
        ("Ẩn danh", null, HttpStatusCode.Unauthorized), ("Quản lý", AuthQuanLy, quanLy)
    };

    protected static decimal Dec(JsonElement e, string ten) => e.GetProperty(ten).GetDecimal();
    protected static int Int(JsonElement e, string ten) => e.GetProperty(ten).GetInt32();

    protected async Task<int> MaVaiTroAsync(string tenVaiTro)
        => (await LayAsync<List<RoleDto>>("/api/v1/roles", AuthQuanLy)).Single(x => x.TenVaiTro == tenVaiTro).MaVaiTro;

    protected async Task<int> MaQuyenAsync(string tenQuyen)
        => (await LayAsync<List<PermissionDto>>("/api/v1/permissions", AuthQuanLy)).Single(x => x.TenQuyen == tenQuyen).MaQuyen;

    protected async Task<(HttpStatusCode Status, byte[] Noi, HttpResponseMessage Resp)> TaiAsync(string url, AuthenticationHeaderValue? auth)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = auth;
        var resp = await Client.SendAsync(request);
        return (resp.StatusCode, await resp.Content.ReadAsByteArrayAsync(), resp);
    }

    protected static List<List<string>> DocCsv(string noi)
    {
        var dong = new List<List<string>>();
        var hang = new List<string>();
        var o = new StringBuilder();
        var trongNhay = false;
        for (var i = 0; i < noi.Length; i++)
        {
            var c = noi[i];
            if (trongNhay)
            {
                if (c == '"') { if (i + 1 < noi.Length && noi[i + 1] == '"') { o.Append('"'); i++; } else trongNhay = false; }
                else o.Append(c);
            }
            else if (c == '"') trongNhay = true;
            else if (c == ',') { hang.Add(o.ToString()); o.Clear(); }
            else if (c == '\r') { }
            else if (c == '\n') { hang.Add(o.ToString()); o.Clear(); dong.Add(hang); hang = new List<string>(); }
            else o.Append(c);
        }
        if (o.Length > 0 || hang.Count > 0) { hang.Add(o.ToString()); dong.Add(hang); }
        return dong;
    }

    protected sealed record O(string Gia, string Kieu, bool CoCongThuc);

    protected static Dictionary<string, List<List<O>>> DocXlsx(byte[] noi)
    {
        using var zip = new ZipArchive(new MemoryStream(noi), ZipArchiveMode.Read);
        XDocument Doc(string ten) { using var s = zip.GetEntry(ten)!.Open(); return XDocument.Load(s); }
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XNamespace rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XNamespace pr = "http://schemas.openxmlformats.org/package/2006/relationships";
        var chuoi = zip.GetEntry("xl/sharedStrings.xml") is null ? new List<string>()
            : Doc("xl/sharedStrings.xml").Root!.Elements(ns + "si").Select(si => string.Concat(si.Descendants(ns + "t").Select(t => t.Value))).ToList();
        var dich = Doc("xl/_rels/workbook.xml.rels").Root!.Elements(pr + "Relationship").ToDictionary(r => (string)r.Attribute("Id")!, r => (string)r.Attribute("Target")!);
        var kq = new Dictionary<string, List<List<O>>>();
        foreach (var sh in Doc("xl/workbook.xml").Root!.Element(ns + "sheets")!.Elements(ns + "sheet"))
        {
            var target = dich[(string)sh.Attribute(rel + "id")!].TrimStart('/');
            var path = target.StartsWith("xl/") ? target : "xl/" + target;
            var rows = new List<List<O>>();
            foreach (var r in Doc(path).Root!.Descendants(ns + "row"))
            {
                var cells = new List<O>();
                foreach (var c in r.Elements(ns + "c"))
                {
                    var t = (string?)c.Attribute("t") ?? "n";
                    var v = c.Element(ns + "v")?.Value ?? "";
                    var gia = t == "s" && int.TryParse(v, out var idx) && idx < chuoi.Count ? chuoi[idx]
                        : t == "inlineStr" ? string.Concat(c.Descendants(ns + "t").Select(x => x.Value)) : v;
                    cells.Add(new O(gia, t, c.Element(ns + "f") is not null));
                }
                rows.Add(cells);
            }
            kq[(string)sh.Attribute("name")!] = rows;
        }
        return kq;
    }
}
