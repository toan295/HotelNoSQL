using System.Globalization;
using System.Text;
using System.Text.Json;

namespace HotelNoSQL.Web.Helpers;

/// <summary>Hàm thuần hỗ trợ hiển thị đánh giá / hồ sơ loại phòng (dễ unit test).</summary>
public static class DanhGiaHelper
{
    public const int SoNgayDuocSua = 7;
    public const int KichThuocTrang = 5;

    /// <summary>"Nguyễn Văn An" → "Nguyễn V***"; một từ → "A***". Chỉ để hiển thị.</summary>
    public static string RutGonTen(string? ten)
    {
        var p = (ten ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (p.Length == 0) return "Khách";
        if (p.Length == 1) return p[0][..1] + "***";
        return p[0] + " " + p[1][..1] + "***";
    }

    /// <summary>Còn trong 7 ngày kể từ lúc tạo (API vẫn là nơi quyết định cuối cùng).</summary>
    public static bool ConTrong7Ngay(DateTime createdAtUtc, DateTime bayGioUtc)
        => bayGioUtc - DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc) <= TimeSpan.FromDays(SoNgayDuocSua);

    public static int SoTrang(long tong, int kichThuoc = KichThuocTrang) => kichThuoc <= 0 ? 1 : (int)Math.Max(1, Math.Ceiling(tong / (double)kichThuoc));

    public static string ChuanHoaSapXep(string? s) => s?.ToLowerInvariant() switch
    {
        "oldest" => "oldest", "highest" => "highest", "lowest" => "lowest", _ => "newest"
    };

    public static int? ChuanHoaSao(int? sao) => sao is >= 1 and <= 5 ? sao : null;

    /// <summary>Phần trăm cho thanh biểu đồ (0–100).</summary>
    public static int PhanTram(int so, int tong) => tong <= 0 ? 0 : (int)Math.Round(100.0 * so / tong);

    public static string DiemTb(double d) => d.ToString("0.0", CultureInfo.GetCultureInfo("vi-VN"));

    private static readonly Dictionary<string, string> TenThuocTinh = new(StringComparer.OrdinalIgnoreCase)
    {
        ["view"] = "Hướng nhìn", ["areaM2"] = "Diện tích (m²)", ["bedType"] = "Loại giường", ["balcony"] = "Ban công",
        ["bathtub"] = "Bồn tắm", ["bedrooms"] = "Số phòng ngủ", ["smoking"] = "Hút thuốc", ["floorRange"] = "Tầng",
        ["checkIn"] = "Giờ nhận phòng", ["checkOut"] = "Giờ trả phòng", ["extraGuestFee"] = "Phụ thu khách thêm",
        ["petFriendly"] = "Cho phép thú cưng", ["capacity"] = "Sức chứa"
    };

    /// <summary>Tên khóa thân thiện: tra bảng, không có thì tách camelCase ("floorRange" → "Floor range").</summary>
    public static string TenKhoa(string khoa)
    {
        if (TenThuocTinh.TryGetValue(khoa, out var ten)) return ten;
        var sb = new StringBuilder();
        for (var i = 0; i < khoa.Length; i++)
        {
            if (i > 0 && char.IsUpper(khoa[i]) && !char.IsUpper(khoa[i - 1])) sb.Append(' ');
            sb.Append(i == 0 ? char.ToUpperInvariant(khoa[i]) : char.ToLowerInvariant(khoa[i]));
        }
        return sb.ToString();
    }

    /// <summary>Giá trị đơn giản → chuỗi hiển thị: bool → Có/Không, số có "Fee" → VND; mảng/object do view xử lý riêng.</summary>
    public static string GiaTriDon(string khoa, JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.True => "Có",
        JsonValueKind.False => "Không",
        JsonValueKind.Null or JsonValueKind.Undefined => "—",
        JsonValueKind.Number when khoa.Contains("Fee", StringComparison.OrdinalIgnoreCase) && v.TryGetDecimal(out var d) => d.ToVnd(),
        JsonValueKind.Number => v.GetRawText(),
        _ => v.ToString()
    };

    /// <summary>Dựng route giữ trạng thái lọc (bỏ tham số rỗng / mặc định).</summary>
    public static Dictionary<string, string?> RouteLoc(int? trang, int? sao, string? sapXep)
    {
        var d = new Dictionary<string, string?>();
        if (trang is > 1) d["trang"] = trang.Value.ToString(CultureInfo.InvariantCulture);
        if (sao is >= 1 and <= 5) d["sao"] = sao.Value.ToString(CultureInfo.InvariantCulture);
        if (!string.IsNullOrEmpty(sapXep) && sapXep != "newest") d["sapXep"] = sapXep;
        return d;
    }

    /// <summary>Tên nhóm FAQ thân thiện từ category kiểu "chinh-sach".</summary>
    public static string TenNhomFaq(string? category) => category?.ToLowerInvariant() switch
    {
        "chinh-sach" => "Chính sách", "thanh-toan" => "Thanh toán", "dich-vu" => "Dịch vụ", "phong" => "Phòng",
        "vi-tri" => "Vị trí & liên hệ", "chatbot-sql" => "Khác", null or "" => "Khác",
        var c => char.ToUpperInvariant(c[0]) + c[1..].Replace('-', ' ')
    };
}
