using HotelNoSQL.Api.NoSql.Cassandra;
using HotelNoSQL.Domain;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.NoSql.Search;

public enum OutboxResult { NhanRoi, DaXuLy, EsKhongKetNoi }

/// <summary>
/// Đồng bộ SearchOutbox → Elasticsearch (bulk). Mỗi ~3 giây lấy tối đa 100 dòng chưa xử lý.
/// ES không kết nối được: KHÔNG tăng Attempts, ngủ lùi dần 3s → 30s → 60s. Lỗi từng item: Attempts++ (tối đa 10 lần rồi bỏ cuộc).
/// Index theo id (= MaKhach/MaLoai) nên chạy lại an toàn (idempotent).
/// </summary>
public class SearchIndexWorker : BackgroundService
{
    public const int KichThuocLo = 100;
    private static readonly TimeSpan[] Lui = [TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(60)];

    private readonly IServiceScopeFactory _scopes;
    private readonly ISearchClient _client;
    private readonly ElasticOptions _options;
    private readonly SearchOutboxState _state;
    private readonly ILogger<SearchIndexWorker> _logger;
    private readonly ThrottledLog _canhBao = new();
    private bool _daCoChiMuc;

    public SearchIndexWorker(IServiceScopeFactory scopes, ISearchClient client, IOptions<ElasticOptions> options, SearchOutboxState state, ILogger<SearchIndexWorker> logger)
    {
        _scopes = scopes;
        _client = client;
        _options = options.Value;
        _state = state;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled) return;
        _ = _client.WarmUpAsync(); // làm nóng client ngay khi app chạy (không chặn vòng đồng bộ)
        var lanLoi = 0;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                var doi = Lui[0];
                try
                {
                    if (_state.Available)
                    {
                        if (!_daCoChiMuc) { await _client.EnsureIndicesAsync(stoppingToken); _daCoChiMuc = true; }
                        await using var scope = _scopes.CreateAsyncScope();
                        var ctx = scope.ServiceProvider.GetRequiredService<HotelNoSQLDbContext>();
                        var kq = await XuLyMotLoAsync(ctx, _client, stoppingToken);
                        lanLoi = 0;
                        doi = Lui[0];
                    }
                }
                catch (SearchUnavailableException ex)
                {
                    doi = Lui[Math.Min(++lanLoi, Lui.Length - 1)];
                    if (_canhBao.ChoPhep()) _logger.LogWarning("Elasticsearch chưa sẵn sàng, worker đồng bộ ngủ {Giay}s ({Loi})", (int)doi.TotalSeconds, ex.Message);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    doi = Lui[1];
                    if (_canhBao.ChoPhep()) _logger.LogWarning("Worker đồng bộ Elasticsearch gặp lỗi: {Loi}", ex.Message);
                }
                await Task.Delay(doi, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>Xử lý một lô. Ném SearchUnavailableException nếu ES không kết nối được (khi đó dòng outbox giữ nguyên, Attempts không đổi).</summary>
    public static async Task<OutboxResult> XuLyMotLoAsync(HotelNoSQLDbContext ctx, ISearchClient client, CancellationToken ct = default)
    {
        var dong = await ctx.SearchOutboxes
            .Where(x => x.ProcessedAt == null && x.Attempts < SearchOutbox.SoLanThuToiDa)
            .OrderBy(x => x.Id).Take(KichThuocLo).ToListAsync(ct);
        if (dong.Count == 0) return OutboxResult.NhanRoi;

        foreach (var nhom in dong.GroupBy(x => x.EntityType))
        {
            // Mỗi entity chỉ cần thao tác MỚI NHẤT; các dòng cũ cùng entity được đánh dấu xử lý cùng lúc.
            var moiNhat = nhom.GroupBy(x => x.EntityId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Id).Last().Operation);
            var ids = moiNhat.Keys.ToList();
            var ops = new List<BulkOp>();
            string index;

            if (nhom.Key == SearchOutbox.Guest)
            {
                index = SearchMapper.GuestsIndex;
                var cac = await ctx.Khachs.AsNoTracking().Where(k => ids.Contains(k.MaKhach)).ToDictionaryAsync(k => k.MaKhach, ct);
                foreach (var id in ids)
                    ops.Add(moiNhat[id] == SearchOutbox.Upsert && cac.TryGetValue(id, out var k) ? new BulkOp(id, SearchMapper.ToDoc(k)) : new BulkOp(id, null)); // entity đã mất → DELETE
            }
            else
            {
                index = SearchMapper.RoomTypesIndex;
                var cac = await ctx.LoaiPhongs.AsNoTracking().Where(l => ids.Contains(l.MaLoai)).ToDictionaryAsync(l => l.MaLoai, ct);
                foreach (var id in ids)
                    ops.Add(moiNhat[id] == SearchOutbox.Upsert && cac.TryGetValue(id, out var l) ? new BulkOp(id, SearchMapper.ToDoc(l)) : new BulkOp(id, null));
            }

            var outcome = await client.BulkAsync(index, ops, ct); // ném SearchUnavailableException nếu ES tắt → không đụng Attempts
            var bayGio = DateTime.Now;
            foreach (var d in nhom)
            {
                if (!outcome.Items.TryGetValue(d.EntityId, out var loi) || loi is null)
                {
                    d.ProcessedAt = bayGio;
                    d.LastError = null;
                }
                else
                {
                    d.Attempts++;
                    d.LastError = loi.Length > 500 ? loi[..500] : loi;
                }
            }
        }
        await ctx.SaveChangesAsync(ct); // chỉ cập nhật SearchOutbox → interceptor bỏ qua
        return OutboxResult.DaXuLy;
    }
}
