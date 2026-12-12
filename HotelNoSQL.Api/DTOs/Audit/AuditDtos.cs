namespace HotelNoSQL.Api.DTOs.Audit;

public class AuditLogQuery
{
    public DateOnly? TuNgay { get; set; }
    public DateOnly? DenNgay { get; set; }

    public string? TaiKhoan { get; set; }

    public string? Q { get; set; }

    public string? KetQua { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}

public class AuditLogDto
{
    public long MaNhatKy { get; set; }
    public DateTime ThoiGian { get; set; }
    public string TaiKhoan { get; set; } = null!;

    public string? NguoiThucHien { get; set; }
    public string HanhDong { get; set; } = null!;
    public string MoTaHanhDong { get; set; } = null!;
    public string? DoiTuongTacDong { get; set; }
    public string? ChiTiet { get; set; }
    public string? ChiTietDeDoc { get; set; }
    public string KetQua { get; set; } = null!;
    public string? MaLoi { get; set; }
}
