using HotelNoSQL.Api.Middlewares;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;

namespace HotelNoSQL.Api.NoSql.Mongo;

/// <summary>Đăng ký quy ước ánh xạ BSON (camelCase, bỏ qua field lạ) cho các POCO trong namespace này. Gọi nhiều lần vẫn an toàn.</summary>
public static class MongoMapping
{
    private static readonly object Khoa = new();
    private static bool _daDangKy;

    public static void Register()
    {
        lock (Khoa)
        {
            if (_daDangKy) return;
            var pack = new ConventionPack { new CamelCaseElementNameConvention(), new IgnoreExtraElementsConvention(true) };
            ConventionRegistry.Register("HotelNoSqlMongo", pack, t => t.Namespace == typeof(MongoMapping).Namespace);
            _daDangKy = true;
        }
    }
}

/// <summary>Vi phạm chỉ mục duy nhất (E11000) — repository dịch từ MongoWriteException để tầng service không phụ thuộc driver.</summary>
public class DuplicateKeyException : Exception
{
    public DuplicateKeyException(string message, Exception? inner = null) : base(message, inner) { }

    public static bool Is(Exception ex)
        => ex is MongoWriteException { WriteError.Category: ServerErrorCategory.DuplicateKey }
           || ex is MongoBulkWriteException { WriteErrors.Count: > 0 } b && b.WriteErrors.Any(e => e.Category == ServerErrorCategory.DuplicateKey)
           || ex is MongoCommandException { Code: 11000 };
}

/// <summary>
/// Chạy lệnh Mongo và đổi mọi lỗi kết nối/timeout/driver thành 503 "MONGO_KHONG_KHA_DUNG"
/// để các endpoint Mongo hỏng không kéo theo endpoint cũ. DuplicateKeyException được để lọt cho service xử lý (409).
/// </summary>
public class MongoExecutor
{
    public const string MaLoi = "MONGO_KHONG_KHA_DUNG";
    public const string ThongBao = "Kho dữ liệu MongoDB tạm thời không khả dụng, vui lòng thử lại sau.";

    private readonly MongoOptions _options;
    private readonly ILogger<MongoExecutor> _logger;

    public MongoExecutor(IOptions<MongoOptions> options, ILogger<MongoExecutor> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<T> RunAsync<T>(Func<Task<T>> viec)
    {
        if (!_options.Enabled) throw new ApiException(StatusCodes.Status503ServiceUnavailable, MaLoi, ThongBao);
        try
        {
            return await viec();
        }
        catch (Exception ex) when (ex is TimeoutException or MongoException)
        {
            _logger.LogWarning("MongoDB lỗi: {Loi}", ex.Message);
            throw new ApiException(StatusCodes.Status503ServiceUnavailable, MaLoi, ThongBao);
        }
    }

    public async Task RunAsync(Func<Task> viec) => await RunAsync(async () => { await viec(); return true; });
}

/// <summary>Chuẩn hóa phân trang dùng chung.</summary>
public static class Paging
{
    public static (int Page, int PageSize) Normalize(int page, int pageSize, int mac = 10, int toiDa = 50)
        => (Math.Max(page, 1), pageSize <= 0 ? mac : Math.Min(pageSize, toiDa));
}

/// <summary>Chuyển BsonDocument ↔ JSON để API trả/nhận "object tự do" (attributes, policies).</summary>
public static class BsonJson
{
    public static System.Text.Json.Nodes.JsonObject ToJsonObject(BsonDocument? doc)
        => doc is null || doc.ElementCount == 0
            ? new System.Text.Json.Nodes.JsonObject()
            : System.Text.Json.Nodes.JsonNode.Parse(doc.ToJson(new MongoDB.Bson.IO.JsonWriterSettings { OutputMode = MongoDB.Bson.IO.JsonOutputMode.RelaxedExtendedJson }))!.AsObject();

    public static BsonDocument ToBson(System.Text.Json.Nodes.JsonObject? obj)
        => obj is null ? new BsonDocument() : BsonDocument.Parse(obj.ToJsonString());
}
