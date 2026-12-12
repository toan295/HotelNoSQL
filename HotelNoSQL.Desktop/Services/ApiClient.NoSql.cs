using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace HotelNoSQL.Desktop.Services;

// ===== DTO: giám sát NoSQL (health / Redis / Elasticsearch) =====
public sealed class NoSqlHealthDto
{
    public string Name { get; init; } = "";
    public string Status { get; init; } = "";      // up | down | disabled
    public long LatencyMs { get; init; }
    public string? Detail { get; init; }
}

public sealed class SearchStatusDto
{
    public bool EngineUp { get; init; }
    public int OutboxPending { get; init; }
    public int OutboxFailed { get; init; }
    public DateTime? LastProcessedAt { get; init; }
    public Dictionary<string, long?> IndexCounts { get; init; } = new();
}

public sealed class ReindexKetQuaDto
{
    public int Guests { get; init; }
    public int RoomTypes { get; init; }
    public long TookMs { get; init; }
}

public sealed class RedisGiuPhongDto
{
    public string MaPhieuDat { get; init; } = "";
    public string? MaKhach { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public long SecondsLeft { get; init; }
}

public sealed class RedisKhoaDangNhapDto
{
    public string User { get; init; } = "";
    public long Fails { get; init; }
    public long SecondsLeft { get; init; }
    public bool Locked { get; init; }
}

public sealed class RedisTongQuanDto
{
    public bool Up { get; init; }
    public List<RedisGiuPhongDto> Holds { get; init; } = [];
    public List<RedisKhoaDangNhapDto> LoginLocks { get; init; } = [];
    public int AvailabilityKeys { get; init; }
}

// ===== DTO: nhật ký Cassandra =====
public sealed class AuditNoSqlDto
{
    public string UserId { get; init; } = "";
    public string ActionType { get; init; } = "";
    public string? EntityType { get; init; }
    public string? EntityId { get; init; }
    public string Result { get; init; } = "";
    public string? ErrorCode { get; init; }
    public string? Detail { get; init; }
    public string? Ip { get; init; }
    public DateTimeOffset EventTime { get; init; }
}

public sealed class TinhTrangPhongNoSqlDto
{
    public string RoomId { get; init; } = "";
    public DateTimeOffset ChangedAt { get; init; }
    public string OldStatus { get; init; } = "";
    public string NewStatus { get; init; } = "";
    public string? ChangedBy { get; init; }
    public string? Note { get; init; }
}

public sealed class LuuTruNoSqlDto
{
    public DateTimeOffset CheckinTime { get; init; }
    public string BookingRoomId { get; init; } = "";
    public string FullName { get; init; } = "";
    public string? IdType { get; init; }
    public string? IdNumber { get; init; }
    public string? Nationality { get; init; }
    public string RoomNo { get; init; } = "";
    public DateOnly? ExpectedCheckout { get; init; }
}

public sealed class MauTimKiemDto
{
    public DateOnly? Checkin { get; init; }
    public DateOnly? Checkout { get; init; }
    public int? Guests { get; init; }
    public int Count { get; init; }
}

public sealed class ThongKeTimKiemDto
{
    public DateOnly Day { get; init; }
    public int TotalSearches { get; init; }
    public int NoResultSearches { get; init; }
    public List<MauTimKiemDto> TopPatterns { get; init; } = [];
    public Dictionary<string, int> ByHour { get; init; } = new();
}

public sealed class BackfillKetQuaDto
{
    public int AuditRows { get; init; }
    public int RoomStatusRows { get; init; }
}

public sealed class TrangNoSqlDto<T>
{
    public List<T> Items { get; init; } = [];
    public string? NextPageState { get; init; }
}

// ===== DTO: tìm khách bằng Elasticsearch =====
public sealed class KhachEsDto
{
    public string MaKhach { get; init; } = "";
    public string HoTen { get; init; } = "";
    public string? SoDT { get; init; }
    public string? Email { get; init; }
    public string? Cccd { get; init; }
    public double? Score { get; init; }
}

public sealed class TimKhachEsKetQuaDto
{
    public string Engine { get; init; } = "";
    public long Total { get; init; }
    public List<KhachEsDto> Items { get; init; } = [];
}

public sealed class GoiYDto
{
    public string Id { get; init; } = "";
    public string Label { get; init; } = "";
}

public sealed class GoiYKetQuaDto
{
    public string Engine { get; init; } = "";
    public List<GoiYDto> Items { get; init; } = [];
}

public sealed class PhanHoiNoSqlTrang<T>
{
    public bool Success { get; init; }
    public List<T>? Data { get; init; }
    public MetaNoSql? Meta { get; init; }
}

public sealed class MetaNoSql { public string? NextPageState { get; init; } }

public partial class ApiClient
{
    // ----- health (endpoint này trả mảng thô, không bọc ApiResponse) -----
    public async Task<List<NoSqlHealthDto>> GetNoSqlHealthAsync(CancellationToken ct = default)
    {
        using var request = Create(HttpMethod.Get, "api/system/nosql-health");
        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) throw await LoiTuPhanHoiAsync(response);
        return await response.Content.ReadFromJsonAsync<List<NoSqlHealthDto>>(JsonOptions, ct) ?? [];
    }

    // ----- Elasticsearch: trạng thái / đánh chỉ mục lại -----
    public Task<SearchStatusDto> GetSearchStatusAsync() => GetAsync<SearchStatusDto>("api/v1/search/status");
    public Task<ReindexKetQuaDto> DanhChiMucLaiAsync() => PostAsync<object, ReindexKetQuaDto>("api/v1/search/reindex?type=all", new { });

    // ----- Redis -----
    public Task<RedisTongQuanDto> GetRedisTongQuanAsync() => GetAsync<RedisTongQuanDto>("api/v1/system/redis/overview");
    public Task MoKhoaDangNhapRedisAsync(string user)
        => PostAsync<object, object>($"api/v1/system/redis/login-locks/{Uri.EscapeDataString(user)}/unlock", new { });

    // ----- Cassandra -----
    public Task<TrangNoSqlDto<AuditNoSqlDto>> GetNhatKyTheoNguoiDungAsync(string user, string thang, int limit, string? pageState)
        => GetTrangNoSqlAsync<AuditNoSqlDto>($"api/v1/audit-logs/nosql/by-user?user={Uri.EscapeDataString(user)}&month={Uri.EscapeDataString(thang)}&limit={limit}{PageStateQuery(pageState)}");

    public Task<TrangNoSqlDto<AuditNoSqlDto>> GetNhatKyTheoHanhDongAsync(string action, DateTime ngay, int limit, string? pageState)
        => GetTrangNoSqlAsync<AuditNoSqlDto>($"api/v1/audit-logs/nosql/by-action?action={Uri.EscapeDataString(action)}&day={ngay:yyyy-MM-dd}&limit={limit}{PageStateQuery(pageState)}");

    public Task<List<TinhTrangPhongNoSqlDto>> GetLichSuTinhTrangPhongNoSqlAsync(string maPhong, string thang)
        => GetAsync<List<TinhTrangPhongNoSqlDto>>($"api/v1/rooms/{Uri.EscapeDataString(maPhong)}/status-history/nosql?month={Uri.EscapeDataString(thang)}");

    public Task<List<LuuTruNoSqlDto>> GetNhatKyLuuTruNoSqlAsync(DateTime ngay)
        => GetAsync<List<LuuTruNoSqlDto>>($"api/v1/stays/log?date={ngay:yyyy-MM-dd}");

    public Task<ThongKeTimKiemDto> GetThongKeTimKiemAsync(DateTime ngay)
        => GetAsync<ThongKeTimKiemDto>($"api/v1/reports/search-log?day={ngay:yyyy-MM-dd}");

    public Task<BackfillKetQuaDto> DongBoLaiNhatKyAsync(DateTime tuNgay, DateTime denNgay)
        => PostAsync<object, BackfillKetQuaDto>($"api/v1/audit-logs/nosql/backfill?from={tuNgay:yyyy-MM-dd}&to={denNgay:yyyy-MM-dd}", new { });

    private static string PageStateQuery(string? pageState) => string.IsNullOrEmpty(pageState) ? "" : "&pageState=" + Uri.EscapeDataString(pageState);

    // Phản hồi dạng { data:[...], meta:{ nextPageState } } (phân trang bằng PagingState của Cassandra).
    private async Task<TrangNoSqlDto<T>> GetTrangNoSqlAsync<T>(string url)
    {
        using var request = Create(HttpMethod.Get, url);
        using var response = await _httpClient.SendAsync(request);
        if (response.StatusCode == HttpStatusCode.Unauthorized && await ThuLamMoiTokenAsync())
        {
            using var requestMoi = Create(HttpMethod.Get, url);
            using var responseMoi = await _httpClient.SendAsync(requestMoi);
            return await DocTrangNoSqlAsync<T>(responseMoi);
        }
        return await DocTrangNoSqlAsync<T>(response);
    }

    private async Task<TrangNoSqlDto<T>> DocTrangNoSqlAsync<T>(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode) throw await LoiTuPhanHoiAsync(response);
        var data = await response.Content.ReadFromJsonAsync<PhanHoiNoSqlTrang<T>>(JsonOptions);
        if (data?.Success != true || data.Data is null) throw new LoiYeuCauApi(response.StatusCode, "API khong tra du lieu.");
        return new TrangNoSqlDto<T> { Items = data.Data, NextPageState = data.Meta?.NextPageState };
    }

    // ----- Tìm khách bằng Elasticsearch (có hủy request cũ khi gõ tiếp) -----
    public Task<TimKhachEsKetQuaDto> TimKhachElasticAsync(string tuKhoa, int page, int pageSize, CancellationToken ct = default)
        => GetCoHuyAsync<TimKhachEsKetQuaDto>($"api/v1/search/guests?q={Uri.EscapeDataString(tuKhoa)}&page={page}&pageSize={pageSize}", ct);

    public Task<GoiYKetQuaDto> GoiYKhachAsync(string tuKhoa, int size, CancellationToken ct = default)
        => GetCoHuyAsync<GoiYKetQuaDto>($"api/v1/search/suggest?type=guests&size={size}&q={Uri.EscapeDataString(tuKhoa)}", ct);

    private async Task<T> GetCoHuyAsync<T>(string url, CancellationToken ct)
    {
        using var request = Create(HttpMethod.Get, url);
        using var response = await _httpClient.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized && await ThuLamMoiTokenAsync())
        {
            using var requestMoi = Create(HttpMethod.Get, url);
            using var responseMoi = await _httpClient.SendAsync(requestMoi, ct);
            return await DocKetQuaAsync<T>(responseMoi);
        }
        return await DocKetQuaAsync<T>(response);
    }
}
