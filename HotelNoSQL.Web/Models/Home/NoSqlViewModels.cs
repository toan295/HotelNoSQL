using System.Text.Json;

namespace HotelNoSQL.Web.Models.Home;

// ===== Dữ liệu PHỤ từ MongoDB / Elasticsearch (API có thể trả 503 hoặc tắt → các khối này chỉ ẩn đi, trang vẫn chạy) =====

public class ReviewCriteriaViewModel
{
    public int? Cleanliness { get; set; }
    public int? Location { get; set; }
    public int? Service { get; set; }
    public int? Value { get; set; }
}

public class ReviewViewModel
{
    public string Id { get; set; } = null!;
    public string BookingRoomId { get; set; } = "";
    public string RoomTypeId { get; set; } = "";
    public string GuestName { get; set; } = "";
    public int Rating { get; set; }
    public ReviewCriteriaViewModel? Criteria { get; set; }
    public string? Comment { get; set; }
    public string Status { get; set; } = "visible";
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? StatusReason { get; set; }
}

public class ReviewPageViewModel
{
    public List<ReviewViewModel> Items { get; set; } = new();
    public long Total { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 5;
}

public class ReviewStatsViewModel
{
    public string RoomTypeId { get; set; } = "";
    public double AverageRating { get; set; }
    public int TotalReviews { get; set; }
    public Dictionary<string, int> Histogram { get; set; } = new();
    public Dictionary<string, double?> Criteria { get; set; } = new();
}

public class ProfileDescriptionViewModel
{
    public string? Vi { get; set; }
    public string? En { get; set; }
}

public class RoomTypeProfileViewModel
{
    public string RoomTypeId { get; set; } = "";
    public string Name { get; set; } = "";
    public ProfileDescriptionViewModel? Description { get; set; }
    public List<string> Amenities { get; set; } = new();
    public JsonElement? Attributes { get; set; }
    public JsonElement? Policies { get; set; }
}

/// <summary>Trang chi tiết loại phòng = thông tin SQL + khối phụ (null nếu không tải được).</summary>
public class RoomTypeDetailViewModel : RoomTypeViewModel
{
    public RoomTypeProfileViewModel? HoSo { get; set; }
    public ReviewStatsViewModel? ThongKe { get; set; }
    public ReviewPageViewModel? DanhGia { get; set; }
    public bool DanhGiaLoi { get; set; }          // Mongo lỗi → hiện thông báo nhẹ
    public int Trang { get; set; } = 1;
    public int? Sao { get; set; }
    public string SapXep { get; set; } = "newest";
}

// ----- Tìm kiếm Elasticsearch -----
public class SearchPageResultViewModel<T>
{
    public string Engine { get; set; } = "";
    public long Total { get; set; }
    public List<T> Items { get; set; } = new();
}

public class RoomTypeHitViewModel
{
    public string MaLoai { get; set; } = "";
    public string Ten { get; set; } = "";
    public string? MoTa { get; set; }
    public long Gia { get; set; }
    public int SucChua { get; set; }
    public List<string> TienNghi { get; set; } = new();
}

public class SuggestResultViewModel
{
    public string Engine { get; set; } = "";
    public List<SuggestItemViewModel> Items { get; set; } = new();
}

public class SuggestItemViewModel
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
}

// ----- FAQ -----
public class FaqViewModel
{
    public string Id { get; set; } = "";
    public string Category { get; set; } = "";
    public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
    public double? Score { get; set; }
}

public class FaqPageViewModel
{
    public string? Q { get; set; }
    public List<FaqViewModel> Items { get; set; } = new();
    public string? ThongBaoLoi { get; set; }
}
