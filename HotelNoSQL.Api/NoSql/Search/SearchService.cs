using System.Diagnostics;
using System.Globalization;
using System.Text;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.NoSql.Cassandra;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.NoSql.Search;

public class ReindexResultDto
{
    public int Guests { get; set; }
    public int RoomTypes { get; set; }
    public long TookMs { get; set; }
}

public class SearchStatusDto
{
    public bool EngineUp { get; set; }
    public int OutboxPending { get; set; }
    public int OutboxFailed { get; set; }
    public DateTime? LastProcessedAt { get; set; }
    public Dictionary<string, long?> IndexCounts { get; set; } = new();
}

public interface ISearchService
{
    Task<SearchPageResult<GuestHit>> SearchGuestsAsync(string? q, int page, int pageSize);
    Task<SearchPageResult<RoomTypeHit>> SearchRoomTypesAsync(RoomTypeFilter filter, int page, int pageSize);
    Task<SuggestResult> SuggestAsync(string type, string? q, int size);
    Task<ReindexResultDto> ReindexAsync(string type);
    Task<SearchStatusDto> StatusAsync();
}

public class SearchService : ISearchService
{
    private const int KichThuocLoReindex = 200;

    private readonly ISearchClient _es;
    private readonly IGuestService _guests;
    private readonly HotelNoSQLDbContext _context;
    private readonly IHotelLog _log;
    private readonly ILogger<SearchService> _logger;

    public SearchService(ISearchClient es, IGuestService guests, HotelNoSQLDbContext context, ILogger<SearchService> logger, IHotelLog? log = null)
    {
        _es = es;
        _guests = guests;
        _context = context;
        _logger = logger;
        _log = log ?? NullHotelLog.Instance;
    }

    /// <summary>Bỏ dấu + hạ chữ thường (đ→d) để so khớp "gần giống" phía SQL fallback.</summary>
    public static string BoDau(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var d = s.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var c in d)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }

    // ===================== Khách =====================
    public async Task<SearchPageResult<GuestHit>> SearchGuestsAsync(string? q, int page, int pageSize)
    {
        var tu = SearchLimits.ChuanHoaQ(q) ?? throw new ApiException(400, "THIEU_TU_KHOA", "Cần nhập từ khóa tìm kiếm (q).", "q");
        var (p, ps) = SearchLimits.PhanTrang(page, pageSize);
        try
        {
            var r = await _es.SearchGuestsAsync(tu, p, ps);
            return new SearchPageResult<GuestHit>
            {
                Engine = "elasticsearch", Total = r.Total, Took = r.Took, Page = p, PageSize = ps,
                // Hiển thị từ _source của ES, không truy vấn SQL từng dòng. CCCD che giống API khách hiện tại (chỉ hiện 4 số cuối).
                Items = r.Hits.Select(h => new GuestHit
                {
                    MaKhach = h.Doc.RefId, HoTen = h.Doc.FullName, SoDT = h.Doc.Phone, Email = h.Doc.Email,
                    Cccd = GuestService.CheCccd(h.Doc.IdNumber), Score = h.Score is { } s ? Math.Round(s, 3) : null
                }).ToList()
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not ApiException)
        {
            _logger.LogWarning("Tìm khách bằng Elasticsearch lỗi, chuyển sang SQL: {Loi}", ex.Message);
            var (items, total) = await _guests.SearchAsync(tu, p, ps);
            return new SearchPageResult<GuestHit>
            {
                Engine = "sql-fallback", Total = total, Page = p, PageSize = ps,
                Items = items.Select(g => new GuestHit { MaKhach = g.MaKhach, HoTen = g.HoTen, SoDT = g.SoDT, Email = g.Email, Cccd = g.CCCD }).ToList() // GuestDto đã che CCCD
            };
        }
    }

    // ===================== Loại phòng =====================
    public async Task<SearchPageResult<RoomTypeHit>> SearchRoomTypesAsync(RoomTypeFilter f, int page, int pageSize)
    {
        var (p, ps) = SearchLimits.PhanTrang(page, pageSize);
        SearchPageResult<RoomTypeHit> kq;
        try
        {
            var r = await _es.SearchRoomTypesAsync(f, p, ps);
            kq = new SearchPageResult<RoomTypeHit>
            {
                Engine = "elasticsearch", Total = r.Total, Took = r.Took, Page = p, PageSize = ps,
                Items = r.Hits.Select(h => new RoomTypeHit
                {
                    MaLoai = h.Doc.RefId, Ten = h.Doc.Name, MoTa = h.Doc.Description, Gia = h.Doc.PricePerNight, SucChua = h.Doc.Capacity,
                    TienNghi = h.Doc.Amenities, Score = h.Score is { } s ? Math.Round(s, 3) : null
                }).ToList()
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not ApiException)
        {
            _logger.LogWarning("Tìm loại phòng bằng Elasticsearch lỗi, chuyển sang SQL: {Loi}", ex.Message);
            kq = await RoomTypesSqlAsync(f, p, ps);
        }

        // Nhật ký tìm kiếm sang Cassandra (chỉ khi có từ khóa). SearchLogEvent cho phép checkin/checkout null nên truyền null (không phải bịa ngày).
        if (f.Q is not null)
        {
            var bayGio = DateTimeOffset.Now;
            _log.EnqueueSearch(new SearchLogEvent(DateOnly.FromDateTime(bayGio.DateTime), bayGio, Guid.NewGuid(), f.Q, null, null, f.Guests, (int)Math.Min(kq.Total, int.MaxValue)));
        }
        return kq;
    }

    // Bảng LoaiPhongs rất nhỏ nên lọc trong bộ nhớ (bỏ dấu, không phân biệt hoa thường) — tương đương tìm LIKE không dấu.
    private async Task<SearchPageResult<RoomTypeHit>> RoomTypesSqlAsync(RoomTypeFilter f, int p, int ps)
    {
        var tatCa = await _context.LoaiPhongs.AsNoTracking().OrderBy(x => x.DonGia).ThenBy(x => x.MaLoai).ToListAsync();
        var tu = f.Q is null ? [] : BoDau(f.Q).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var ds = tatCa.Where(l =>
        {
            var doc = SearchMapper.ToDoc(l);
            var hay = BoDau(l.TenLoai + " " + doc.Description + " " + l.TienNghi);
            if (!tu.All(hay.Contains)) return false;
            if (f.MinPrice is { } lo && l.DonGia < lo) return false;
            if (f.MaxPrice is { } hi && l.DonGia > hi) return false;
            if (f.Guests is { } g && l.SoNguoiTieuChuan < g) return false;
            var tn = doc.Amenities.Select(BoDau).ToList();
            return f.Amenities.All(a => tn.Any(x => x.Contains(BoDau(a))));
        }).ToList();
        return new SearchPageResult<RoomTypeHit>
        {
            Engine = "sql-fallback", Total = ds.Count, Page = p, PageSize = ps,
            Items = ds.Skip((p - 1) * ps).Take(ps).Select(l =>
            {
                var d = SearchMapper.ToDoc(l);
                return new RoomTypeHit { MaLoai = l.MaLoai, Ten = l.TenLoai, MoTa = d.Description, Gia = d.PricePerNight, SucChua = d.Capacity, TienNghi = d.Amenities };
            }).ToList()
        };
    }

    // ===================== Gợi ý =====================
    public async Task<SuggestResult> SuggestAsync(string type, string? q, int size)
    {
        var tu = SearchLimits.ChuanHoaQ(q);
        var n = SearchLimits.KichThuocGoiY(size);
        if (tu is null) return new SuggestResult { Engine = "elasticsearch" };
        try
        {
            var r = await _es.SuggestAsync(type, tu, n);
            return new SuggestResult { Engine = "elasticsearch", Items = r.Select(x => new SuggestItem { Id = x.Id, Label = x.Label }).ToList() };
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not ApiException)
        {
            _logger.LogWarning("Gợi ý bằng Elasticsearch lỗi, chuyển sang SQL: {Loi}", ex.Message);
            var khoa = BoDau(tu);
            if (type == "guests")
            {
                var (items, _) = await _guests.SearchAsync(tu, 1, n);
                return new SuggestResult { Engine = "sql-fallback", Items = items.Select(g => new SuggestItem { Id = g.MaKhach, Label = g.HoTen }).ToList() };
            }
            var lp = (await _context.LoaiPhongs.AsNoTracking().OrderBy(x => x.TenLoai).ToListAsync()).Where(x => BoDau(x.TenLoai).Contains(khoa)).Take(n);
            return new SuggestResult { Engine = "sql-fallback", Items = lp.Select(x => new SuggestItem { Id = x.MaLoai, Label = x.TenLoai }).ToList() };
        }
    }

    // ===================== Reindex / status =====================
    public async Task<ReindexResultDto> ReindexAsync(string type)
    {
        type = (type ?? "all").ToLowerInvariant();
        if (type is not ("all" or "guests" or "roomtypes"))
            throw new ApiException(400, "LOAI_KHONG_HOP_LE", "type chỉ nhận all, guests hoặc roomtypes.", "type");
        var sw = Stopwatch.StartNew();
        var kq = new ReindexResultDto();
        try
        {
            await _es.EnsureIndicesAsync();
            if (type is "all" or "guests")
            {
                var cuoi = "";
                while (true)
                {
                    var lo = await _context.Khachs.AsNoTracking().Where(k => string.Compare(k.MaKhach, cuoi) > 0).OrderBy(k => k.MaKhach).Take(KichThuocLoReindex).ToListAsync();
                    if (lo.Count == 0) break;
                    await BulkVaKiemTraAsync(SearchMapper.GuestsIndex, lo.Select(k => new BulkOp(k.MaKhach, SearchMapper.ToDoc(k))).ToList());
                    kq.Guests += lo.Count;
                    cuoi = lo[^1].MaKhach;
                }
            }
            if (type is "all" or "roomtypes")
            {
                var cuoi = "";
                while (true)
                {
                    var lo = await _context.LoaiPhongs.AsNoTracking().Where(l => string.Compare(l.MaLoai, cuoi) > 0).OrderBy(l => l.MaLoai).Take(KichThuocLoReindex).ToListAsync();
                    if (lo.Count == 0) break;
                    await BulkVaKiemTraAsync(SearchMapper.RoomTypesIndex, lo.Select(l => new BulkOp(l.MaLoai, SearchMapper.ToDoc(l))).ToList());
                    kq.RoomTypes += lo.Count;
                    cuoi = lo[^1].MaLoai;
                }
            }
        }
        catch (SearchUnavailableException)
        {
            throw new ApiException(503, "ELASTIC_KHONG_KHA_DUNG", "Elasticsearch tạm thời không khả dụng, chưa thể đánh chỉ mục lại.");
        }
        kq.TookMs = sw.ElapsedMilliseconds;
        return kq;
    }

    private async Task BulkVaKiemTraAsync(string index, List<BulkOp> ops)
    {
        var outcome = await _es.BulkAsync(index, ops);
        var loi = outcome.Items.Where(x => x.Value is not null).Take(3).ToList();
        if (loi.Count > 0) throw new ApiException(500, "REINDEX_LOI", $"Lỗi đánh chỉ mục {index}: " + string.Join("; ", loi.Select(x => $"{x.Key}: {x.Value}")));
    }

    public async Task<SearchStatusDto> StatusAsync()
    {
        var pending = await _context.SearchOutboxes.CountAsync(x => x.ProcessedAt == null && x.Attempts < SearchOutbox.SoLanThuToiDa);
        var failed = await _context.SearchOutboxes.CountAsync(x => x.ProcessedAt == null && x.Attempts >= SearchOutbox.SoLanThuToiDa);
        var last = await _context.SearchOutboxes.MaxAsync(x => x.ProcessedAt);
        var up = await _es.PingAsync();
        return new SearchStatusDto
        {
            EngineUp = up, OutboxPending = pending, OutboxFailed = failed, LastProcessedAt = last,
            IndexCounts = new()
            {
                ["guests"] = up ? await _es.CountAsync(SearchMapper.GuestsIndex) : null,
                ["roomtypes"] = up ? await _es.CountAsync(SearchMapper.RoomTypesIndex) : null
            }
        };
    }
}
