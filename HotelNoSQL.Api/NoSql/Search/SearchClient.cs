using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Core.Bulk;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Elastic.Transport;
using Elastic.Transport.Products.Elasticsearch;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.NoSql.Search;

/// <summary>ES không kết nối/không phản hồi được (khác lỗi dữ liệu): worker KHÔNG tăng Attempts, tìm kiếm chuyển sang fallback SQL.</summary>
public class SearchUnavailableException : Exception
{
    public SearchUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
}

public record BulkOp(string Id, object? Doc); // Doc = null → DELETE

/// <summary>Kết quả bulk theo từng id: null = thành công, chuỗi = lỗi của item đó.</summary>
public class BulkOutcome
{
    public Dictionary<string, string?> Items { get; } = new();
}

public record EsHits<T>(long Total, long Took, List<(T Doc, double? Score)> Hits);

/// <summary>Tầng bao Elasticsearch (tách interface để giả lập trong test). Mọi lỗi kết nối → SearchUnavailableException.</summary>
public interface ISearchClient
{
    Task<bool> PingAsync(CancellationToken ct = default);
    /// <summary>Gọi "làm nóng" client (JIT, kết nối) với timeout dài; không bao giờ ném lỗi. Tránh báo "down" giả ở lần gọi đầu.</summary>
    Task WarmUpAsync();
    Task EnsureIndicesAsync(CancellationToken ct = default);
    Task<BulkOutcome> BulkAsync(string index, IReadOnlyList<BulkOp> ops, CancellationToken ct = default);
    Task<EsHits<GuestDoc>> SearchGuestsAsync(string q, int page, int pageSize, CancellationToken ct = default);
    Task<EsHits<RoomTypeDoc>> SearchRoomTypesAsync(RoomTypeFilter f, int page, int pageSize, CancellationToken ct = default);
    Task<List<(string Id, string Label)>> SuggestAsync(string type, string q, int size, CancellationToken ct = default);
    Task<long?> CountAsync(string index, CancellationToken ct = default);
}

public class ElasticSearchClient : ISearchClient
{
    // Mapping/settings giống db/elasticsearch/init.sh (số replica 0 vì chạy đơn node). Hằng số, không chứa dữ liệu người dùng.
    private const string Settings = """
        "settings":{"index":{"number_of_replicas":0},"analysis":{
         "char_filter":{"d_map":{"type":"mapping","mappings":["đ=>d","Đ=>D"]}},
         "filter":{"edge":{"type":"edge_ngram","min_gram":2,"max_gram":15}},
         "analyzer":{
          "vi_fold":{"type":"custom","char_filter":["d_map"],"tokenizer":"standard","filter":["lowercase","asciifolding"]},
          "vi_suggest":{"type":"custom","char_filter":["d_map"],"tokenizer":"standard","filter":["lowercase","asciifolding","edge"]}}}}
        """;

    private const string RoomTypesMapping = """
        "mappings":{"properties":{
         "kind":{"type":"keyword"},"refId":{"type":"keyword"},
         "name":{"type":"text","analyzer":"vi_fold","fields":{"suggest":{"type":"text","analyzer":"vi_suggest","search_analyzer":"vi_fold"}}},
         "description":{"type":"text","analyzer":"vi_fold"},
         "amenities":{"type":"keyword","fields":{"fold":{"type":"text","analyzer":"vi_fold"}}},
         "pricePerNight":{"type":"long"},"capacity":{"type":"integer"}}}
        """;

    private const string GuestsMapping = """
        "mappings":{"properties":{
         "refId":{"type":"keyword"},
         "fullName":{"type":"text","analyzer":"vi_fold","fields":{"suggest":{"type":"text","analyzer":"vi_suggest","search_analyzer":"vi_fold"}}},
         "phone":{"type":"keyword"},"idNumber":{"type":"keyword"},"email":{"type":"keyword"}}}
        """;

    private readonly ElasticsearchClient _client;
    private readonly ILogger<ElasticSearchClient> _logger;
    private long _tamNgungDen;

    public ElasticSearchClient(ElasticsearchClient client, ILogger<ElasticSearchClient> logger)
    {
        _client = client;
        _logger = logger;
    }

    // ---- lỗi kết nối → SearchUnavailableException (mạch ngắt 10s để tìm kiếm không phải chờ timeout lặp lại) ----
    private static bool KhongVoiToi(ElasticsearchResponse r)
        => !r.IsValidResponse && (r.ApiCallDetails.HttpStatusCode is null or 502 or 503 or 504);

    private void Chan()
    {
        if (Environment.TickCount64 < Interlocked.Read(ref _tamNgungDen))
            throw new SearchUnavailableException("Elasticsearch tạm ngưng (vừa lỗi kết nối).");
    }

    private T Kiem<T>(T r) where T : ElasticsearchResponse
    {
        if (KhongVoiToi(r))
        {
            Interlocked.Exchange(ref _tamNgungDen, Environment.TickCount64 + 10_000);
            _logger.LogWarning("Elasticsearch không kết nối được: {Loi}", r.ApiCallDetails.OriginalException?.Message ?? "không phản hồi");
            throw new SearchUnavailableException("Không kết nối được Elasticsearch.", r.ApiCallDetails.OriginalException);
        }
        Interlocked.Exchange(ref _tamNgungDen, 0);
        return r;
    }

    private async Task<T> ChayAsync<T>(Func<Task<T>> viec) where T : ElasticsearchResponse
    {
        Chan();
        try { return Kiem(await viec()); }
        catch (Exception ex) when (ex is not SearchUnavailableException and not OperationCanceledException)
        {
            Interlocked.Exchange(ref _tamNgungDen, Environment.TickCount64 + 10_000);
            throw new SearchUnavailableException("Lỗi khi gọi Elasticsearch: " + ex.Message, ex);
        }
    }

    public async Task WarmUpAsync()
    {
        try
        {
            await _client.PingAsync(new PingRequest { RequestConfiguration = new RequestConfiguration { RequestTimeout = TimeSpan.FromSeconds(20) } });
        }
        catch
        {
            // Elasticsearch tắt lúc khởi động: bỏ qua.
        }
    }

    public async Task<bool> PingAsync(CancellationToken ct = default)
    {
        try { return (await _client.PingAsync(ct)).IsValidResponse; }
        catch { return false; }
    }

    public async Task EnsureIndicesAsync(CancellationToken ct = default)
    {
        foreach (var (name, mapping) in new[] { (SearchMapper.RoomTypesIndex, RoomTypesMapping), (SearchMapper.GuestsIndex, GuestsMapping) })
        {
            var exists = await ChayAsync(() => _client.Indices.ExistsAsync(name, ct));
            if (exists.Exists) continue; // đã có → bỏ qua (idempotent)
            var res = await _client.Transport.RequestAsync<StringResponse>(Elastic.Transport.HttpMethod.PUT, name,
                PostData.String("{" + Settings + "," + mapping + "}"), cancellationToken: ct);
            if (!res.ApiCallDetails.HasSuccessfulStatusCode && (res.ApiCallDetails.HttpStatusCode is null || res.ApiCallDetails.HttpStatusCode >= 500))
                throw new SearchUnavailableException("Không tạo được chỉ mục " + name);
        }
    }

    public async Task<BulkOutcome> BulkAsync(string index, IReadOnlyList<BulkOp> ops, CancellationToken ct = default)
    {
        var outcome = new BulkOutcome();
        if (ops.Count == 0) return outcome;
        var req = new BulkRequest(index) { Operations = new List<IBulkOperation>() };
        foreach (var op in ops)
        {
            if (op.Doc is null) req.Operations.Add(new BulkDeleteOperation(op.Id));
            else req.Operations.Add(new BulkIndexOperation<object>(op.Doc) { Id = op.Id });
        }
        var res = await ChayAsync(() => _client.BulkAsync(req, ct));
        foreach (var op in ops) outcome.Items[op.Id] = null;
        foreach (var item in res.ItemsWithErrors)
        {
            // delete một tài liệu không tồn tại (404) coi như thành công
            if (item.Status == 404 && string.Equals(item.Operation, "delete", StringComparison.OrdinalIgnoreCase)) continue;
            outcome.Items[item.Id ?? ""] = item.Error?.Reason ?? "lỗi không rõ";
        }
        return outcome;
    }

    public async Task<EsHits<GuestDoc>> SearchGuestsAsync(string q, int page, int pageSize, CancellationToken ct = default)
    {
        // q đi qua API typed của client (không ghép chuỗi vào JSON). Fuzziness AUTO + tiền tố cho số điện thoại / CCCD gõ dở.
        var res = await ChayAsync(() => _client.SearchAsync<GuestDoc>(s => s
            .Index(SearchMapper.GuestsIndex)
            .From((page - 1) * pageSize).Size(pageSize)
            .Query(qq => qq.Bool(b => b
                .Should(
                    sh => sh.MultiMatch(mm => mm
                        .Query(q)
                        .Fields(new[] { "fullName^3", "fullName.suggest", "email", "phone", "idNumber" })
                        .Fuzziness(new Fuzziness("AUTO"))
                        .PrefixLength(1)),
                    sh => sh.Prefix(p => p.Field("phone").Value(q)),
                    sh => sh.Prefix(p => p.Field("idNumber").Value(q)))
                .MinimumShouldMatch(1))), ct));
        return new EsHits<GuestDoc>(res.Total, res.Took, res.Hits.Where(h => h.Source is not null).Select(h => (h.Source!, h.Score)).ToList());
    }

    public async Task<EsHits<RoomTypeDoc>> SearchRoomTypesAsync(RoomTypeFilter f, int page, int pageSize, CancellationToken ct = default)
    {
        var filters = new List<Query>();
        foreach (var a in f.Amenities)
            filters.Add(new MatchPhraseQuery(new Field("amenities.fold")) { Query = a }); // không phân biệt hoa/thường/dấu
        if (f.MinPrice is not null || f.MaxPrice is not null)
            filters.Add(new NumberRangeQuery(new Field("pricePerNight")) { Gte = f.MinPrice, Lte = f.MaxPrice });
        if (f.Guests is { } g)
            filters.Add(new NumberRangeQuery(new Field("capacity")) { Gte = g });

        var res = await ChayAsync(() => _client.SearchAsync<RoomTypeDoc>(s =>
        {
            s.Index(SearchMapper.RoomTypesIndex).From((page - 1) * pageSize).Size(pageSize);
            if (f.Q is { } q)
                s.Query(qq => qq.Bool(b => b
                    .Must(m => m.MultiMatch(mm => mm.Query(q).Fields(new[] { "name^3", "description" }).Fuzziness(new Fuzziness("AUTO"))))
                    .Filter(filters.ToArray())));
            else
            {
                s.Query(qq => qq.Bool(b => b.Filter(filters.ToArray())));
                s.Sort(so => so.Field(new Field("pricePerNight"), new FieldSort { Order = SortOrder.Asc })); // không có q: rẻ nhất trước
            }
        }, ct));
        return new EsHits<RoomTypeDoc>(res.Total, res.Took, res.Hits.Where(h => h.Source is not null).Select(h => (h.Source!, h.Score)).ToList());
    }

    public async Task<List<(string Id, string Label)>> SuggestAsync(string type, string q, int size, CancellationToken ct = default)
    {
        if (type == "guests")
        {
            var r = await ChayAsync(() => _client.SearchAsync<GuestDoc>(s => s.Index(SearchMapper.GuestsIndex).Size(size)
                .Query(qq => qq.Match(m => m.Field("fullName.suggest").Query(q))), ct));
            return r.Hits.Where(h => h.Source is not null).Select(h => (h.Source!.RefId, h.Source.FullName)).ToList();
        }
        var rt = await ChayAsync(() => _client.SearchAsync<RoomTypeDoc>(s => s.Index(SearchMapper.RoomTypesIndex).Size(size)
            .Query(qq => qq.Match(m => m.Field("name.suggest").Query(q))), ct));
        return rt.Hits.Where(h => h.Source is not null).Select(h => (h.Source!.RefId, h.Source.Name)).ToList();
    }

    public async Task<long?> CountAsync(string index, CancellationToken ct = default)
    {
        try
        {
            var r = await _client.CountAsync(c => c.Indices(index), ct);
            return r.IsValidResponse ? r.Count : null;
        }
        catch { return null; }
    }
}
