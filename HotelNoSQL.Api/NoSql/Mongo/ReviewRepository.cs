using MongoDB.Bson;
using MongoDB.Driver;

namespace HotelNoSQL.Api.NoSql.Mongo;

public record ReviewListQuery(string RoomTypeId, int? MinRating, string Sort, int Page, int PageSize);

/// <summary>Truy vấn quản trị: liệt kê MỌI đánh giá (kể cả hidden/seed). Status: null = tất cả | visible | hidden.</summary>
public record ReviewAdminQuery(string? Status, string? RoomTypeId, int? MinRating, int? MaxRating, string? Q, string Sort, int Page, int PageSize);

public record ReviewStatsResult(double AverageRating, int TotalReviews, Dictionary<int, int> Histogram, Dictionary<string, double?> Criteria);

public record RoomTypeRatingRow(string RoomTypeId, double AverageRating, int TotalReviews);

public interface IReviewRepository
{
    /// <summary>Ném DuplicateKeyException nếu bookingRoomId đã có đánh giá.</summary>
    Task InsertAsync(ReviewDoc review);
    Task<ReviewDoc?> GetByIdAsync(string id);
    Task<(List<ReviewDoc> Items, long Total)> ListVisibleAsync(ReviewListQuery query);
    Task<(List<ReviewDoc> Items, long Total)> ListAdminAsync(ReviewAdminQuery query);
    Task<List<ReviewDoc>> ListByGuestAsync(string guestId);
    Task<ReviewStatsResult> StatsAsync(string roomTypeId);
    Task<List<RoomTypeRatingRow>> OverviewAsync();
    Task ReplaceAsync(ReviewDoc review);
    Task<bool> DeleteAsync(string id);
}

/// <summary>Quy tắc thuần (không phụ thuộc Mongo) để dễ unit test.</summary>
public static class ReviewRules
{
    public const int SoNgayDuocSua = 7;
    public const int DoDaiComment = 1000;

    public static string BookingRoomId(string maPhieuDat, string maPhong) => $"{maPhieuDat}:{maPhong}";

    public static bool HopLeSao(int? v, bool batBuoc) => v is null ? !batBuoc : v is >= 1 and <= 5;

    public static bool CoTheSua(DateTime createdAtUtc, DateTime bayGioUtc) => bayGioUtc - createdAtUtc <= TimeSpan.FromDays(SoNgayDuocSua);

    /// <summary>Trả (field, tăng dần?) cho tham số sort: newest|oldest|highest|lowest.</summary>
    public static (string Field, bool Asc)[] KeySapXep(string? sort) => sort?.ToLowerInvariant() switch
    {
        "oldest" => [("createdAt", true)],
        "highest" => [("rating", false), ("createdAt", false)],
        "lowest" => [("rating", true), ("createdAt", false)],
        _ => [("createdAt", false)] // newest (mặc định)
    };
}

public class ReviewRepository : IReviewRepository
{
    private readonly IMongoCollection<ReviewDoc> _col;

    public ReviewRepository(IMongoDatabase db)
    {
        MongoMapping.Register();
        _col = db.GetCollection<ReviewDoc>("reviews");
    }

    public async Task InsertAsync(ReviewDoc review)
    {
        try { await _col.InsertOneAsync(review); }
        catch (Exception ex) when (DuplicateKeyException.Is(ex)) { throw new DuplicateKeyException("Đã có đánh giá cho lượt ở này.", ex); }
    }

    public async Task<ReviewDoc?> GetByIdAsync(string id)
        => ObjectId.TryParse(id, out _) ? await _col.Find(x => x.Id == id).FirstOrDefaultAsync() : null;

    public async Task<(List<ReviewDoc> Items, long Total)> ListVisibleAsync(ReviewListQuery q)
    {
        var fb = Builders<ReviewDoc>.Filter;
        var filter = fb.Eq(x => x.RoomTypeId, q.RoomTypeId) & fb.Eq(x => x.Status, "visible");
        if (q.MinRating is { } min) filter &= fb.Gte(x => x.Rating, min);

        var sorts = ReviewRules.KeySapXep(q.Sort)
            .Select(k => k.Asc ? Builders<ReviewDoc>.Sort.Ascending(k.Field) : Builders<ReviewDoc>.Sort.Descending(k.Field));
        var total = await _col.CountDocumentsAsync(filter);
        var items = await _col.Find(filter).Sort(Builders<ReviewDoc>.Sort.Combine(sorts))
            .Skip((q.Page - 1) * q.PageSize).Limit(q.PageSize).ToListAsync();
        return (items, total);
    }

    public async Task<(List<ReviewDoc> Items, long Total)> ListAdminAsync(ReviewAdminQuery q)
    {
        var fb = Builders<ReviewDoc>.Filter;
        var filter = fb.Empty;
        if (!string.IsNullOrEmpty(q.Status)) filter &= fb.Eq(x => x.Status, q.Status);
        if (!string.IsNullOrEmpty(q.RoomTypeId)) filter &= fb.Eq(x => x.RoomTypeId, q.RoomTypeId);
        if (q.MinRating is { } min) filter &= fb.Gte(x => x.Rating, min);
        if (q.MaxRating is { } max) filter &= fb.Lte(x => x.Rating, max);
        if (!string.IsNullOrWhiteSpace(q.Q))
        {
            // Regex đã escape (không ghép chuỗi thô), không phân biệt hoa/thường.
            var re = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(q.Q.Trim()), "i");
            filter &= fb.Or(fb.Regex(x => x.Comment, re), fb.Regex(x => x.GuestName, re));
        }
        var sorts = ReviewRules.KeySapXep(q.Sort)
            .Select(k => k.Asc ? Builders<ReviewDoc>.Sort.Ascending(k.Field) : Builders<ReviewDoc>.Sort.Descending(k.Field));
        var total = await _col.CountDocumentsAsync(filter);
        var items = await _col.Find(filter).Sort(Builders<ReviewDoc>.Sort.Combine(sorts))
            .Skip((q.Page - 1) * q.PageSize).Limit(q.PageSize).ToListAsync();
        return (items, total);
    }

    public Task<List<ReviewDoc>> ListByGuestAsync(string guestId)
        => _col.Find(x => x.GuestId == guestId).SortByDescending(x => x.CreatedAt).ToListAsync();

    // Aggregation: $match visible → $group (trung bình, đếm, từng mức sao, từng tiêu chí).
    public async Task<ReviewStatsResult> StatsAsync(string roomTypeId)
    {
        var pipeline = new[]
        {
            new BsonDocument("$match", new BsonDocument { { "roomTypeId", roomTypeId }, { "status", "visible" } }),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", BsonNull.Value },
                { "avg", new BsonDocument("$avg", "$rating") },
                { "total", new BsonDocument("$sum", 1) },
                { "r1", new BsonDocument("$sum", new BsonDocument("$cond", new BsonArray { new BsonDocument("$eq", new BsonArray { "$rating", 1 }), 1, 0 })) },
                { "r2", new BsonDocument("$sum", new BsonDocument("$cond", new BsonArray { new BsonDocument("$eq", new BsonArray { "$rating", 2 }), 1, 0 })) },
                { "r3", new BsonDocument("$sum", new BsonDocument("$cond", new BsonArray { new BsonDocument("$eq", new BsonArray { "$rating", 3 }), 1, 0 })) },
                { "r4", new BsonDocument("$sum", new BsonDocument("$cond", new BsonArray { new BsonDocument("$eq", new BsonArray { "$rating", 4 }), 1, 0 })) },
                { "r5", new BsonDocument("$sum", new BsonDocument("$cond", new BsonArray { new BsonDocument("$eq", new BsonArray { "$rating", 5 }), 1, 0 })) },
                { "cleanliness", new BsonDocument("$avg", "$criteria.cleanliness") },
                { "location", new BsonDocument("$avg", "$criteria.location") },
                { "service", new BsonDocument("$avg", "$criteria.service") },
                { "value", new BsonDocument("$avg", "$criteria.value") },
            })
        };
        var doc = await _col.Aggregate<BsonDocument>(pipeline).FirstOrDefaultAsync();
        var hist = Enumerable.Range(1, 5).ToDictionary(i => i, _ => 0);
        if (doc is null) return new ReviewStatsResult(0, 0, hist, new() { ["cleanliness"] = null, ["location"] = null, ["service"] = null, ["value"] = null });

        for (var i = 1; i <= 5; i++) hist[i] = doc["r" + i].ToInt32();
        double? Tc(string k) => doc[k].IsBsonNull ? null : Math.Round(doc[k].ToDouble(), 1);
        return new ReviewStatsResult(Math.Round(doc["avg"].ToDouble(), 1), doc["total"].ToInt32(), hist,
            new() { ["cleanliness"] = Tc("cleanliness"), ["location"] = Tc("location"), ["service"] = Tc("service"), ["value"] = Tc("value") });
    }

    public async Task<List<RoomTypeRatingRow>> OverviewAsync()
    {
        var pipeline = new[]
        {
            new BsonDocument("$match", new BsonDocument("status", "visible")),
            new BsonDocument("$group", new BsonDocument { { "_id", "$roomTypeId" }, { "avg", new BsonDocument("$avg", "$rating") }, { "total", new BsonDocument("$sum", 1) } }),
            new BsonDocument("$sort", new BsonDocument("_id", 1))
        };
        var rows = await _col.Aggregate<BsonDocument>(pipeline).ToListAsync();
        return rows.Select(r => new RoomTypeRatingRow(r["_id"].AsString, Math.Round(r["avg"].ToDouble(), 1), r["total"].ToInt32())).ToList();
    }

    public async Task ReplaceAsync(ReviewDoc review) => await _col.ReplaceOneAsync(x => x.Id == review.Id, review);

    public async Task<bool> DeleteAsync(string id)
        => ObjectId.TryParse(id, out _) && (await _col.DeleteOneAsync(x => x.Id == id)).DeletedCount > 0;
}
