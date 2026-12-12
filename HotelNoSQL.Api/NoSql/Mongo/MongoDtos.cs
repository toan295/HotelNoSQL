using System.Text.Json.Nodes;

namespace HotelNoSQL.Api.NoSql.Mongo;

// ---------- Reviews ----------
public class CreateReviewRequest
{
    public string MaPhieuDat { get; set; } = null!;
    public string MaPhong { get; set; } = null!;
    public int? Rating { get; set; }
    public ReviewCriteria? Criteria { get; set; }
    public string? Comment { get; set; }
}

public class UpdateReviewRequest
{
    public int? Rating { get; set; }
    public ReviewCriteria? Criteria { get; set; }
    public string? Comment { get; set; }
}

public class ReviewStatusRequest
{
    public string Status { get; set; } = null!;   // visible | hidden
    public string? LyDo { get; set; }
}

public class ReviewDto
{
    public string Id { get; set; } = null!;
    public string BookingRoomId { get; set; } = null!;
    public string RoomTypeId { get; set; } = null!;
    public string GuestName { get; set; } = null!;
    public int Rating { get; set; }
    public ReviewCriteria? Criteria { get; set; }
    public string? Comment { get; set; }
    public string Status { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? StatusReason { get; set; }
}

public class ReviewPageDto
{
    public List<ReviewDto> Items { get; set; } = new();
    public long Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

/// <summary>Đánh giá cho màn quản trị: thêm thông tin khách, người/lý do ẩn, cờ dữ liệu mẫu.</summary>
public class ReviewAdminDto : ReviewDto
{
    public string GuestId { get; set; } = "";
    public string? StatusChangedBy { get; set; }
    public DateTime? StatusChangedAt { get; set; }
    public bool IsSeed { get; set; }
}

public class ReviewAdminPageDto
{
    public List<ReviewAdminDto> Items { get; set; } = new();
    public long Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class ReviewStatsDto
{
    public string RoomTypeId { get; set; } = null!;
    public double AverageRating { get; set; }
    public int TotalReviews { get; set; }
    public Dictionary<string, int> Histogram { get; set; } = new();
    public Dictionary<string, double?> Criteria { get; set; } = new();
}

public class RoomTypeRatingDto
{
    public string RoomTypeId { get; set; } = null!;
    public string TenLoai { get; set; } = "";
    public double AverageRating { get; set; }
    public int TotalReviews { get; set; }
}

// ---------- Profiles ----------
public class ProfileRequest
{
    public string Name { get; set; } = "";
    public ProfileDescription? Description { get; set; }
    public List<string>? Amenities { get; set; }
    public JsonObject? Attributes { get; set; }     // object tự do
    public List<string>? Images { get; set; }
    public JsonObject? Policies { get; set; }
}

public class ProfileDto
{
    public string RoomTypeId { get; set; } = null!;
    public string Name { get; set; } = "";
    public ProfileDescription Description { get; set; } = new();
    public List<string> Amenities { get; set; } = new();
    public JsonObject Attributes { get; set; } = new();
    public List<string> Images { get; set; } = new();
    public JsonObject Policies { get; set; } = new();
    public DateTime UpdatedAt { get; set; }
}

// ---------- FAQ ----------
public class FaqRequest
{
    public string? Category { get; set; }
    public string Question { get; set; } = null!;
    public string Answer { get; set; } = null!;
    public List<string>? Keywords { get; set; }
    public bool? IsActive { get; set; }
}

public class FaqDto
{
    public string Id { get; set; } = null!;
    public string Category { get; set; } = "";
    public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
    public List<string> Keywords { get; set; } = new();
    public bool IsActive { get; set; }
    public double? Score { get; set; }
}

public class FaqPageDto
{
    public List<FaqDto> Items { get; set; } = new();
    public long Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class FaqImportResultDto
{
    public int Imported { get; set; }
    public int Skipped { get; set; }
}

// ---------- Shift logs ----------
public class ShiftLogRequest
{
    public string Date { get; set; } = null!;
    public string Shift { get; set; } = null!;
    public string? Summary { get; set; }
    public List<ShiftIssue>? Issues { get; set; }
    public string? HandoverNotes { get; set; }
}

public class ShiftLogDto
{
    public string Id { get; set; } = null!;
    public string Date { get; set; } = "";
    public string Shift { get; set; } = "";
    public string AuthorUserName { get; set; } = "";
    public string Summary { get; set; } = "";
    public List<ShiftIssue> Issues { get; set; } = new();
    public string? HandoverNotes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class ShiftLogPageDto
{
    public List<ShiftLogDto> Items { get; set; } = new();
    public long Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
