using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace HotelNoSQL.Api.NoSql.Mongo;

// POCO ánh xạ collection trong hotel_nosql. Tên field (camelCase) khớp db/mongodb/02-seed.js;
// quy ước camelCase + bỏ qua field lạ được đăng ký trong MongoMapping.

public class ReviewCriteria
{
    public int? Cleanliness { get; set; }
    public int? Location { get; set; }
    public int? Service { get; set; }
    public int? Value { get; set; }
}

public class ReviewDoc
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)] public string? Id { get; set; }
    public string BookingRoomId { get; set; } = null!;   // "{MaPhieuDat}:{MaPhong}" — unique index
    public string RoomTypeId { get; set; } = null!;
    public string GuestId { get; set; } = null!;
    public string GuestName { get; set; } = null!;
    public int Rating { get; set; }
    public ReviewCriteria? Criteria { get; set; }
    public string? Comment { get; set; }
    public List<string> Images { get; set; } = new();
    public string Status { get; set; } = "visible";       // visible | hidden
    public bool IsSeed { get; set; }
    public DateTime CreatedAt { get; set; }
    // Các field bổ sung (không có trong seed, bỏ qua khi thiếu):
    [BsonIgnoreIfNull] public DateTime? UpdatedAt { get; set; }
    [BsonIgnoreIfNull] public string? StatusReason { get; set; }
    [BsonIgnoreIfNull] public string? StatusChangedBy { get; set; }
    [BsonIgnoreIfNull] public DateTime? StatusChangedAt { get; set; }
}

public class RoomTypeProfileDoc
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)] public string? Id { get; set; }
    public string RoomTypeId { get; set; } = null!;
    public string Name { get; set; } = "";
    public ProfileDescription Description { get; set; } = new();
    public List<string> Amenities { get; set; } = new();
    // Thuộc tính tự do — mỗi loại phòng một bộ khác nhau (minh họa schema linh hoạt).
    public BsonDocument Attributes { get; set; } = new();
    public List<string> Images { get; set; } = new();
    public BsonDocument Policies { get; set; } = new();
    public DateTime UpdatedAt { get; set; }
}

public class ProfileDescription
{
    public string? Vi { get; set; }
    public string? En { get; set; }
}

public class FaqDoc
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)] public string? Id { get; set; }
    public string Category { get; set; } = "";
    public string Question { get; set; } = null!;
    public string Answer { get; set; } = "";
    public List<string> Keywords { get; set; } = new();
    public bool IsActive { get; set; } = true;
    // Chỉ có khi tìm bằng $text (projection $meta textScore); không ghi xuống DB khi null.
    [BsonIgnoreIfNull] public double? Score { get; set; }
}

public class ShiftIssue
{
    public string? Room { get; set; }
    public string Description { get; set; } = "";
    public bool Resolved { get; set; }
}

public class ShiftLogDoc
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)] public string? Id { get; set; }
    public string Date { get; set; } = null!;            // yyyy-MM-dd (chuỗi → so sánh/lọc theo khoảng ngày được)
    public string Shift { get; set; } = null!;           // SANG | CHIEU | DEM
    public string AuthorUserName { get; set; } = null!;
    public string Summary { get; set; } = "";
    public List<ShiftIssue> Issues { get; set; } = new();
    public string? HandoverNotes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
