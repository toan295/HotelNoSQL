using System.Text.Json.Serialization;
using HotelNoSQL.Domain;

namespace HotelNoSQL.Api.NoSql.Search;

// Document trong Elasticsearch (khớp db/elasticsearch/init.sh). Dùng [JsonPropertyName] để tên field cố định, không phụ thuộc quy ước serializer.

public class GuestDoc
{
    [JsonPropertyName("refId")] public string RefId { get; set; } = null!;
    [JsonPropertyName("fullName")] public string FullName { get; set; } = "";
    [JsonPropertyName("phone")] public string? Phone { get; set; }
    [JsonPropertyName("idNumber")] public string? IdNumber { get; set; }
    [JsonPropertyName("email")] public string? Email { get; set; }
}

public class RoomTypeDoc
{
    [JsonPropertyName("kind")] public string Kind { get; set; } = "roomtype";
    [JsonPropertyName("refId")] public string RefId { get; set; } = null!;
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("amenities")] public List<string> Amenities { get; set; } = new();
    [JsonPropertyName("pricePerNight")] public long PricePerNight { get; set; }
    [JsonPropertyName("capacity")] public int Capacity { get; set; }
}

/// <summary>Ánh xạ thuần entity SQL → document ES (không phụ thuộc client, dễ unit test).</summary>
public static class SearchMapper
{
    public const string GuestsIndex = "guests_idx";
    public const string RoomTypesIndex = "roomtypes_idx";

    public static GuestDoc ToDoc(Khach k) => new()
    {
        RefId = k.MaKhach, FullName = k.HoTen, Phone = k.SoDT, IdNumber = k.CCCD, Email = k.Email
    };

    /// <summary>TienNghi dạng chuỗi "Wifi, Điều hòa; TV" → mảng keyword đã Trim, bỏ rỗng, bỏ trùng.</summary>
    public static List<string> TachTienNghi(string? tienNghi)
        => string.IsNullOrWhiteSpace(tienNghi)
            ? new()
            : tienNghi.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static RoomTypeDoc ToDoc(LoaiPhong lp) => new()
    {
        RefId = lp.MaLoai,
        Name = lp.TenLoai,
        Description = string.Join(". ", new[] { lp.MoTa, lp.LoaiGiuong }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim().TrimEnd('.'))),
        Amenities = TachTienNghi(lp.TienNghi),
        PricePerNight = (long)lp.DonGia,
        Capacity = lp.SoNguoiTieuChuan
    };
}

/// <summary>Chuẩn hóa tham số tìm kiếm (hàm thuần): giới hạn độ dài q, page/pageSize, bộ lọc loại phòng.</summary>
public static class SearchLimits
{
    public const int DoDaiQToiDa = 100;
    public const int PageSizeToiDa = 100;

    public static string? ChuanHoaQ(string? q)
    {
        if (string.IsNullOrWhiteSpace(q)) return null;
        var s = q.Trim();
        return s.Length > DoDaiQToiDa ? s[..DoDaiQToiDa] : s;
    }

    public static (int Page, int PageSize) PhanTrang(int page, int pageSize, int macDinh = 20)
        => (Math.Max(page, 1), pageSize <= 0 ? macDinh : Math.Min(pageSize, PageSizeToiDa));

    public static int KichThuocGoiY(int size) => size <= 0 ? 8 : Math.Min(size, 20);
}

public record RoomTypeFilter(string? Q, List<string> Amenities, long? MinPrice, long? MaxPrice, int? Guests)
{
    public static RoomTypeFilter Tao(string? q, IEnumerable<string>? amenities, long? minPrice, long? maxPrice, int? guests)
    {
        var tn = (amenities ?? []).SelectMany(a => (a ?? "").Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(a => a.Length > 0).Select(a => a.Length > SearchLimits.DoDaiQToiDa ? a[..SearchLimits.DoDaiQToiDa] : a)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(10).ToList();
        if (minPrice is < 0) minPrice = 0;
        if (maxPrice is < 0) maxPrice = 0;
        if (minPrice is { } lo && maxPrice is { } hi && lo > hi) (minPrice, maxPrice) = (hi, lo); // đảo nếu nhập ngược
        return new RoomTypeFilter(SearchLimits.ChuanHoaQ(q), tn, minPrice, maxPrice, guests is > 0 ? guests : null);
    }
}

// ----- DTO trả về -----
public class GuestHit
{
    public string MaKhach { get; set; } = null!;
    public string HoTen { get; set; } = "";
    public string? SoDT { get; set; }
    public string? Email { get; set; }
    public string? Cccd { get; set; }
    public double? Score { get; set; }
}

public class RoomTypeHit
{
    public string MaLoai { get; set; } = null!;
    public string Ten { get; set; } = "";
    public string? MoTa { get; set; }
    public long Gia { get; set; }
    public int SucChua { get; set; }
    public List<string> TienNghi { get; set; } = new();
    public double? Score { get; set; }
}

public class SuggestItem
{
    public string Id { get; set; } = null!;
    public string Label { get; set; } = "";
}

public class SearchPageResult<T>
{
    public string Engine { get; set; } = "elasticsearch";   // elasticsearch | sql-fallback
    public long Total { get; set; }
    public long? Took { get; set; }                          // ms (null với sql-fallback)
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<T> Items { get; set; } = new();
}

public class SuggestResult
{
    public string Engine { get; set; } = "elasticsearch";
    public List<SuggestItem> Items { get; set; } = new();
}
