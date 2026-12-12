using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;

namespace HotelNoSQL.Desktop.Services;

// ===== DTO: nội dung & đánh giá (MongoDB) — màn D26 =====
public sealed class DanhGiaQuanTriDto
{
    public string Id { get; init; } = "";
    public string BookingRoomId { get; init; } = "";
    public string RoomTypeId { get; init; } = "";
    public string GuestId { get; init; } = "";
    public string GuestName { get; init; } = "";
    public int Rating { get; init; }
    public string? Comment { get; init; }
    public string Status { get; init; } = "visible";
    public string? StatusReason { get; init; }
    public string? StatusChangedBy { get; init; }
    public DateTime? StatusChangedAt { get; init; }
    public DateTime CreatedAt { get; init; }
    public bool IsSeed { get; init; }
}

public sealed class TrangDanhGiaQuanTriDto
{
    public List<DanhGiaQuanTriDto> Items { get; init; } = [];
    public long Total { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
}

public sealed class DiemLoaiPhongDto
{
    public string RoomTypeId { get; init; } = "";
    public string TenLoai { get; init; } = "";
    public double AverageRating { get; init; }
    public int TotalReviews { get; init; }
}

public sealed class FaqMongoDto
{
    public string Id { get; init; } = "";
    public string Category { get; init; } = "";
    public string Question { get; init; } = "";
    public string Answer { get; init; } = "";
    public List<string> Keywords { get; init; } = [];
    public bool IsActive { get; init; } = true;
}

public sealed class TrangFaqDto
{
    public List<FaqMongoDto> Items { get; init; } = [];
    public long Total { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
}

public sealed class YeuCauFaqMongo
{
    public string? Category { get; set; }
    public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
    public List<string> Keywords { get; set; } = [];
    public bool IsActive { get; set; } = true;
}

public sealed class KetQuaNhapFaqDto
{
    public int Imported { get; init; }
    public int Skipped { get; init; }
}

public sealed class MoTaHoSoDto
{
    public string? Vi { get; set; }
    public string? En { get; set; }
}

public sealed class HoSoLoaiPhongDto
{
    public string RoomTypeId { get; init; } = "";
    public string Name { get; init; } = "";
    public MoTaHoSoDto Description { get; init; } = new();
    public List<string> Amenities { get; init; } = [];
    public JsonObject Attributes { get; init; } = new();
    public List<string> Images { get; init; } = [];
    public JsonObject Policies { get; init; } = new();
    public DateTime UpdatedAt { get; init; }
}

public sealed class YeuCauHoSoLoaiPhong
{
    public string Name { get; set; } = "";
    public MoTaHoSoDto Description { get; set; } = new();
    public List<string> Amenities { get; set; } = [];
    public JsonObject Attributes { get; set; } = new();
    public List<string> Images { get; set; } = [];
    public JsonObject Policies { get; set; } = new();
}

public sealed class SuCoCaDto
{
    public string? Room { get; set; }
    public string Description { get; set; } = "";
    public bool Resolved { get; set; }
}

public sealed class NhatKyCaDto
{
    public string Id { get; init; } = "";
    public string Date { get; init; } = "";
    public string Shift { get; init; } = "";
    public string AuthorUserName { get; init; } = "";
    public string Summary { get; init; } = "";
    public List<SuCoCaDto> Issues { get; init; } = [];
    public string? HandoverNotes { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

public sealed class TrangNhatKyCaDto
{
    public List<NhatKyCaDto> Items { get; init; } = [];
    public long Total { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
}

public sealed class ThongKeCaDto
{
    public Dictionary<string, int> ShiftCounts { get; init; } = new();
    public int UnresolvedIssues { get; init; }
    public int TotalIssues { get; init; }
}

public sealed class YeuCauNhatKyCa
{
    public string Date { get; set; } = "";
    public string Shift { get; set; } = "";
    public string Summary { get; set; } = "";
    public List<SuCoCaDto> Issues { get; set; } = [];
    public string? HandoverNotes { get; set; }
}

public partial class ApiClient
{
    /// <summary>Mã lỗi/HTTP 503 do API trả khi MongoDB tắt.</summary>
    public static bool LaMongoTat(LoiYeuCauApi ex) => ex.MaLoi == "MONGO_KHONG_KHA_DUNG" || ex.StatusCode == HttpStatusCode.ServiceUnavailable;

    // ----- Duyệt đánh giá -----
    public Task<TrangDanhGiaQuanTriDto> GetDanhGiaQuanTriAsync(string? trangThai, string? maLoai, int? saoToiThieu, string? tuKhoa, string sapXep, int trang, int kichThuoc)
    {
        var q = new List<string> { $"sort={Uri.EscapeDataString(sapXep)}", $"page={trang}", $"pageSize={kichThuoc}" };
        if (!string.IsNullOrEmpty(trangThai)) q.Add("status=" + Uri.EscapeDataString(trangThai));
        if (!string.IsNullOrEmpty(maLoai)) q.Add("roomTypeId=" + Uri.EscapeDataString(maLoai));
        if (saoToiThieu is > 0) q.Add("minRating=" + saoToiThieu);
        if (!string.IsNullOrWhiteSpace(tuKhoa)) q.Add("q=" + Uri.EscapeDataString(tuKhoa.Trim()));
        return GetAsync<TrangDanhGiaQuanTriDto>("api/v1/reviews?" + string.Join("&", q));
    }

    public Task<List<DiemLoaiPhongDto>> GetThongKeDanhGiaAsync() => GetAsync<List<DiemLoaiPhongDto>>("api/v1/reviews/stats/overview");

    public Task DatTrangThaiDanhGiaAsync(string id, bool hien, string? lyDo)
        => PatchAsync<object, object>($"api/v1/reviews/{Uri.EscapeDataString(id)}/status", new { status = hien ? "visible" : "hidden", lyDo });

    public Task XoaDanhGiaAsync(string id) => SendKhongCoNoiDungAsync(HttpMethod.Delete, $"api/v1/reviews/{Uri.EscapeDataString(id)}");

    // ----- FAQ -----
    public Task<TrangFaqDto> GetFaqQuanTriAsync(string? nhom, string? tuKhoa, int trang, int kichThuoc)
    {
        var q = new List<string> { "includeInactive=true", $"page={trang}", $"pageSize={kichThuoc}" };
        if (!string.IsNullOrWhiteSpace(nhom)) q.Add("category=" + Uri.EscapeDataString(nhom.Trim()));
        if (!string.IsNullOrWhiteSpace(tuKhoa)) q.Add("q=" + Uri.EscapeDataString(tuKhoa.Trim()));
        return GetAsync<TrangFaqDto>("api/v1/faqs/admin?" + string.Join("&", q));
    }

    public Task<FaqMongoDto> TaoFaqAsync(YeuCauFaqMongo x) => PostAsync<YeuCauFaqMongo, FaqMongoDto>("api/v1/faqs", x);
    public Task<FaqMongoDto> SuaFaqAsync(string id, YeuCauFaqMongo x) => PutAsync<YeuCauFaqMongo, FaqMongoDto>($"api/v1/faqs/{Uri.EscapeDataString(id)}", x);
    public Task XoaFaqAsync(string id) => SendKhongCoNoiDungAsync(HttpMethod.Delete, $"api/v1/faqs/{Uri.EscapeDataString(id)}");
    public Task<KetQuaNhapFaqDto> NhapFaqTuSqlAsync() => PostAsync<object, KetQuaNhapFaqDto>("api/v1/faqs/import-from-sql", new { });

    // ----- Hồ sơ loại phòng (404 = chưa có hồ sơ → trả null) -----
    public async Task<HoSoLoaiPhongDto?> GetHoSoLoaiPhongAsync(string maLoai)
    {
        try { return await GetAsync<HoSoLoaiPhongDto>($"api/v1/room-types/{Uri.EscapeDataString(maLoai)}/profile"); }
        catch (LoiYeuCauApi ex) when (ex.StatusCode == HttpStatusCode.NotFound && ex.MaLoi == "KHONG_TIM_THAY_HO_SO_LOAI_PHONG") { return null; }
    }

    public Task<HoSoLoaiPhongDto> LuuHoSoLoaiPhongAsync(string maLoai, YeuCauHoSoLoaiPhong x)
        => PutAsync<YeuCauHoSoLoaiPhong, HoSoLoaiPhongDto>($"api/v1/room-types/{Uri.EscapeDataString(maLoai)}/profile", x);

    // ----- Nhật ký ca -----
    public Task<TrangNhatKyCaDto> GetNhatKyCaAsync(DateTime? tu, DateTime? den, string? ca, int trang, int kichThuoc)
    {
        var q = new List<string> { $"page={trang}", $"pageSize={kichThuoc}" };
        if (tu is { } t) q.Add($"from={t:yyyy-MM-dd}");
        if (den is { } d) q.Add($"to={d:yyyy-MM-dd}");
        if (!string.IsNullOrEmpty(ca)) q.Add("shift=" + Uri.EscapeDataString(ca));
        return GetAsync<TrangNhatKyCaDto>("api/v1/shift-logs?" + string.Join("&", q));
    }

    public Task<ThongKeCaDto> GetThongKeCaAsync(DateTime? tu, DateTime? den)
    {
        var q = new List<string>();
        if (tu is { } t) q.Add($"from={t:yyyy-MM-dd}");
        if (den is { } d) q.Add($"to={d:yyyy-MM-dd}");
        return GetAsync<ThongKeCaDto>("api/v1/shift-logs/stats" + (q.Count > 0 ? "?" + string.Join("&", q) : ""));
    }

    public Task<NhatKyCaDto> TaoNhatKyCaAsync(YeuCauNhatKyCa x) => PostAsync<YeuCauNhatKyCa, NhatKyCaDto>("api/v1/shift-logs", x);
    public Task<NhatKyCaDto> SuaNhatKyCaAsync(string id, YeuCauNhatKyCa x) => PutAsync<YeuCauNhatKyCa, NhatKyCaDto>($"api/v1/shift-logs/{Uri.EscapeDataString(id)}", x);
    public Task XoaNhatKyCaAsync(string id) => SendKhongCoNoiDungAsync(HttpMethod.Delete, $"api/v1/shift-logs/{Uri.EscapeDataString(id)}");
}
