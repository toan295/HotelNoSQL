using MongoDB.Bson;
using MongoDB.Driver;

namespace HotelNoSQL.Api.NoSql.Mongo;

// ===================== Hồ sơ loại phòng =====================
public interface IProfileRepository
{
    Task<RoomTypeProfileDoc?> GetAsync(string roomTypeId);
    Task UpsertAsync(RoomTypeProfileDoc doc);
    Task<List<RoomTypeProfileDoc>> SearchAsync(string? amenity, string? view);
}

public class ProfileRepository : IProfileRepository
{
    // Collation strength 1: không phân biệt hoa/thường và dấu tiếng Việt ("ban cong" khớp "ban công").
    private static readonly Collation KhongDau = new("en", strength: CollationStrength.Primary);
    private readonly IMongoCollection<RoomTypeProfileDoc> _col;

    public ProfileRepository(IMongoDatabase db)
    {
        MongoMapping.Register();
        _col = db.GetCollection<RoomTypeProfileDoc>("room_type_profiles");
    }

    public Task<RoomTypeProfileDoc?> GetAsync(string roomTypeId)
        => _col.Find(x => x.RoomTypeId == roomTypeId).FirstOrDefaultAsync()!;

    public async Task UpsertAsync(RoomTypeProfileDoc doc)
    {
        // Giữ nguyên _id cũ nếu đã có: thay thế toàn bộ trừ _id.
        var cu = await _col.Find(x => x.RoomTypeId == doc.RoomTypeId).Project(x => x.Id).FirstOrDefaultAsync();
        doc.Id = cu;
        await _col.ReplaceOneAsync(x => x.RoomTypeId == doc.RoomTypeId, doc, new ReplaceOptions { IsUpsert = true });
    }

    public async Task<List<RoomTypeProfileDoc>> SearchAsync(string? amenity, string? view)
    {
        var fb = Builders<RoomTypeProfileDoc>.Filter;
        var filter = fb.Empty;
        if (!string.IsNullOrWhiteSpace(amenity)) filter &= fb.AnyEq(x => x.Amenities, amenity.Trim());
        if (!string.IsNullOrWhiteSpace(view)) filter &= new BsonDocumentFilterDefinition<RoomTypeProfileDoc>(new BsonDocument("attributes.view", view.Trim()));
        return await _col.Find(filter, new FindOptions { Collation = KhongDau }).SortBy(x => x.RoomTypeId).ToListAsync();
    }
}

// ===================== FAQ =====================
public record FaqAdminQuery(string? Category, string? Q, bool IncludeInactive, int Page, int PageSize);

public interface IFaqRepository
{
    /// <summary>Quản trị: liệt kê cả FAQ isActive=false (nếu IncludeInactive), lọc nhóm, tìm theo regex đã escape.</summary>
    Task<(List<FaqDoc> Items, long Total)> ListAdminAsync(FaqAdminQuery query);
    Task<List<FaqDoc>> SearchTextAsync(string q, int limit);
    Task<List<FaqDoc>> ListByCategoryAsync();
    Task<FaqDoc?> GetByIdAsync(string id);
    Task InsertAsync(FaqDoc faq);
    Task ReplaceAsync(FaqDoc faq);
    Task<bool> DeleteAsync(string id);
    Task<HashSet<string>> ExistingQuestionsAsync();
    Task InsertManyAsync(IEnumerable<FaqDoc> faqs);
}

public class FaqRepository : IFaqRepository
{
    private readonly IMongoCollection<FaqDoc> _col;

    public FaqRepository(IMongoDatabase db)
    {
        MongoMapping.Register();
        _col = db.GetCollection<FaqDoc>("faqs");
    }

    // $text trên text index (question + keywords, default_language none), xếp theo textScore.
    public Task<List<FaqDoc>> SearchTextAsync(string q, int limit)
        => _col.Find(Builders<FaqDoc>.Filter.Text(q) & Builders<FaqDoc>.Filter.Eq(x => x.IsActive, true))
            .Project<FaqDoc>(Builders<FaqDoc>.Projection.MetaTextScore("score"))
            .Sort(Builders<FaqDoc>.Sort.MetaTextScore("score"))
            .Limit(limit).ToListAsync();

    public async Task<(List<FaqDoc> Items, long Total)> ListAdminAsync(FaqAdminQuery q)
    {
        var fb = Builders<FaqDoc>.Filter;
        var filter = fb.Empty;
        if (!q.IncludeInactive) filter &= fb.Eq(x => x.IsActive, true);
        if (!string.IsNullOrWhiteSpace(q.Category)) filter &= fb.Eq(x => x.Category, q.Category.Trim());
        if (!string.IsNullOrWhiteSpace(q.Q))
        {
            var re = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(q.Q.Trim()), "i");
            filter &= fb.Or(fb.Regex(x => x.Question, re), fb.Regex(x => x.Answer, re), fb.Regex("keywords", re));
        }
        var total = await _col.CountDocumentsAsync(filter);
        var items = await _col.Find(filter).SortBy(x => x.Category).ThenBy(x => x.Question)
            .Skip((q.Page - 1) * q.PageSize).Limit(q.PageSize).ToListAsync();
        return (items, total);
    }

    public Task<List<FaqDoc>> ListByCategoryAsync()
        => _col.Find(x => x.IsActive).SortBy(x => x.Category).ThenBy(x => x.Question).ToListAsync();

    public async Task<FaqDoc?> GetByIdAsync(string id)
        => ObjectId.TryParse(id, out _) ? await _col.Find(x => x.Id == id).FirstOrDefaultAsync() : null;

    public Task InsertAsync(FaqDoc faq) => _col.InsertOneAsync(faq);
    public async Task ReplaceAsync(FaqDoc faq) => await _col.ReplaceOneAsync(x => x.Id == faq.Id, faq);

    public async Task<bool> DeleteAsync(string id)
        => ObjectId.TryParse(id, out _) && (await _col.DeleteOneAsync(x => x.Id == id)).DeletedCount > 0;

    public async Task<HashSet<string>> ExistingQuestionsAsync()
        => (await _col.Find(FilterDefinition<FaqDoc>.Empty).Project(x => x.Question).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public async Task InsertManyAsync(IEnumerable<FaqDoc> faqs)
    {
        var ds = faqs.ToList();
        if (ds.Count > 0) await _col.InsertManyAsync(ds);
    }
}

// ===================== Nhật ký ca =====================
public record ShiftLogQuery(string? From, string? To, string? Shift, int Page, int PageSize);

public record ShiftLogStats(Dictionary<string, int> ShiftCounts, int UnresolvedIssues, int TotalIssues);

public interface IShiftLogRepository
{
    Task InsertAsync(ShiftLogDoc doc);
    Task<ShiftLogDoc?> GetByIdAsync(string id);
    Task<(List<ShiftLogDoc> Items, long Total)> ListAsync(ShiftLogQuery query);
    Task ReplaceAsync(ShiftLogDoc doc);
    Task<bool> DeleteAsync(string id);
    Task<ShiftLogStats> StatsAsync(string? from, string? to);
}

public class ShiftLogRepository : IShiftLogRepository
{
    private readonly IMongoCollection<ShiftLogDoc> _col;

    public ShiftLogRepository(IMongoDatabase db)
    {
        MongoMapping.Register();
        _col = db.GetCollection<ShiftLogDoc>("shift_logs");
    }

    private static FilterDefinition<ShiftLogDoc> Loc(string? from, string? to, string? shift)
    {
        var fb = Builders<ShiftLogDoc>.Filter;
        var f = fb.Empty;
        // date là chuỗi yyyy-MM-dd nên so sánh từ điển = so sánh theo ngày.
        if (!string.IsNullOrEmpty(from)) f &= fb.Gte(x => x.Date, from);
        if (!string.IsNullOrEmpty(to)) f &= fb.Lte(x => x.Date, to);
        if (!string.IsNullOrEmpty(shift)) f &= fb.Eq(x => x.Shift, shift);
        return f;
    }

    public Task InsertAsync(ShiftLogDoc doc) => _col.InsertOneAsync(doc);

    public async Task<ShiftLogDoc?> GetByIdAsync(string id)
        => ObjectId.TryParse(id, out _) ? await _col.Find(x => x.Id == id).FirstOrDefaultAsync() : null;

    public async Task<(List<ShiftLogDoc> Items, long Total)> ListAsync(ShiftLogQuery q)
    {
        var f = Loc(q.From, q.To, q.Shift);
        var total = await _col.CountDocumentsAsync(f);
        var items = await _col.Find(f).SortByDescending(x => x.Date).ThenByDescending(x => x.CreatedAt)
            .Skip((q.Page - 1) * q.PageSize).Limit(q.PageSize).ToListAsync();
        return (items, total);
    }

    public async Task ReplaceAsync(ShiftLogDoc doc) => await _col.ReplaceOneAsync(x => x.Id == doc.Id, doc);

    public async Task<bool> DeleteAsync(string id)
        => ObjectId.TryParse(id, out _) && (await _col.DeleteOneAsync(x => x.Id == id)).DeletedCount > 0;

    // Aggregation: đếm ca theo shift, và $unwind issues để đếm issue chưa giải quyết.
    public async Task<ShiftLogStats> StatsAsync(string? from, string? to)
    {
        var match = Loc(from, to, null);
        var theoCa = await _col.Aggregate().Match(match)
            .Group(new BsonDocument { { "_id", "$shift" }, { "n", new BsonDocument("$sum", 1) } }).ToListAsync();
        var issues = await _col.Aggregate().Match(match)
            .Unwind("issues")
            .Group(new BsonDocument
            {
                { "_id", BsonNull.Value },
                { "total", new BsonDocument("$sum", 1) },
                { "open", new BsonDocument("$sum", new BsonDocument("$cond", new BsonArray { new BsonDocument("$eq", new BsonArray { "$issues.resolved", false }), 1, 0 })) }
            }).FirstOrDefaultAsync();

        var ca = new Dictionary<string, int> { ["SANG"] = 0, ["CHIEU"] = 0, ["DEM"] = 0 };
        foreach (var d in theoCa) ca[d["_id"].AsString] = d["n"].ToInt32();
        return new ShiftLogStats(ca, issues?["open"].ToInt32() ?? 0, issues?["total"].ToInt32() ?? 0);
    }
}

// ===================== Chỉ mục (idempotent) =====================
public static class MongoIndexes
{
    /// <summary>Tạo các chỉ mục giống db/mongodb/01-init-indexes.js. Cùng key + option nên chạy lại không lỗi.</summary>
    public static async Task EnsureAsync(IMongoDatabase db, CancellationToken ct = default)
    {
        MongoMapping.Register();
        var reviews = db.GetCollection<ReviewDoc>("reviews");
        await reviews.Indexes.CreateOneAsync(new CreateIndexModel<ReviewDoc>(Builders<ReviewDoc>.IndexKeys.Ascending(x => x.BookingRoomId), new CreateIndexOptions { Unique = true }), cancellationToken: ct);
        await reviews.Indexes.CreateOneAsync(new CreateIndexModel<ReviewDoc>(Builders<ReviewDoc>.IndexKeys.Ascending(x => x.RoomTypeId).Ascending(x => x.Status).Descending(x => x.CreatedAt)), cancellationToken: ct);
        await reviews.Indexes.CreateOneAsync(new CreateIndexModel<ReviewDoc>(Builders<ReviewDoc>.IndexKeys.Ascending(x => x.Rating)), cancellationToken: ct);

        var profiles = db.GetCollection<RoomTypeProfileDoc>("room_type_profiles");
        await profiles.Indexes.CreateOneAsync(new CreateIndexModel<RoomTypeProfileDoc>(Builders<RoomTypeProfileDoc>.IndexKeys.Ascending(x => x.RoomTypeId), new CreateIndexOptions { Unique = true }), cancellationToken: ct);

        var faqs = db.GetCollection<FaqDoc>("faqs");
        await faqs.Indexes.CreateOneAsync(new CreateIndexModel<FaqDoc>(Builders<FaqDoc>.IndexKeys.Text(x => x.Question).Text(x => x.Keywords), new CreateIndexOptions { DefaultLanguage = "none" }), cancellationToken: ct);

        var logs = db.GetCollection<ShiftLogDoc>("shift_logs");
        await logs.Indexes.CreateOneAsync(new CreateIndexModel<ShiftLogDoc>(Builders<ShiftLogDoc>.IndexKeys.Ascending(x => x.Date).Ascending(x => x.Shift)), cancellationToken: ct);
    }
}

/// <summary>Chạy nền lúc khởi động: thử tạo chỉ mục, nuốt lỗi (Mongo tắt thì thử lại vài lần, không làm app sập).</summary>
public class MongoIndexInitializer : BackgroundService
{
    private readonly IServiceProvider _sp;
    private readonly Microsoft.Extensions.Options.IOptions<MongoOptions> _options;
    private readonly ILogger<MongoIndexInitializer> _logger;

    public MongoIndexInitializer(IServiceProvider sp, Microsoft.Extensions.Options.IOptions<MongoOptions> options, ILogger<MongoIndexInitializer> logger)
    {
        _sp = sp;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Value.Enabled) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            for (var lan = 1; lan <= 10 && !stoppingToken.IsCancellationRequested; lan++)
            {
                try
                {
                    await MongoIndexes.EnsureAsync(_sp.GetRequiredService<IMongoDatabase>(), stoppingToken);
                    _logger.LogInformation("MongoDB: đã đảm bảo chỉ mục.");
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning("MongoDB chưa sẵn sàng để tạo chỉ mục (lần {Lan}): {Loi}", lan, ex.Message);
                    await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
