using System.ComponentModel.DataAnnotations;

namespace HotelNoSQL.Api.DTOs.Facilities;

public class FacilityRequest
{
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string Ten { get; set; } = null!;
    public int SoLuong { get; set; } = 1;
    [StringLength(30, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string TinhTrang { get; set; } = null!;

    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? LyDo { get; set; }

    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? GhiChu { get; set; }

    [StringLength(10, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? MaPhong { get; set; }
}

public class FacilityTransferRequest
{
    [StringLength(10, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? MaPhongMoi { get; set; }

    public int? SoLuong { get; set; }

    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string LyDo { get; set; } = null!;
}

public class FacilityDto
{
    public string MaSo { get; set; } = null!;
    public string Ten { get; set; } = null!;
    public int SoLuong { get; set; }
    public string TinhTrang { get; set; } = null!;
    public string? MaPhong { get; set; }
}

public class FacilityManageItemDto
{
    public string MaSo { get; set; } = null!;
    public string Ten { get; set; } = null!;
    public int SoLuong { get; set; }
    public string TinhTrang { get; set; } = null!;
    public string? MaPhong { get; set; }
    public string? TenPhong { get; set; }
    public int? Tang { get; set; }
    public string? GhiChu { get; set; }
    public DateTime? TinhTrangTuLuc { get; set; }
    public string? LyDoTinhTrang { get; set; }
    public DateTime? NgayTao { get; set; }
    public DateTime? CapNhatLuc { get; set; }
    public string? NguoiCapNhat { get; set; }
    public int? SoNgayHong { get; set; }
    public bool CanXuLy { get; set; }
    public string? GoiY { get; set; }
    public bool CoTheXoa { get; set; }
    public string? LyDoKhongXoa { get; set; }
}

public class FacilityStatusCountDto
{
    public string TinhTrang { get; set; } = null!;
    public int SoDong { get; set; }
    public int SoLuong { get; set; }
}

public class FacilityRoomIssueDto
{
    public string MaPhong { get; set; } = null!;
    public string TenPhong { get; set; } = null!;
    public int Tang { get; set; }
    public string TinhTrangPhong { get; set; } = null!;
    public int SoThietBiHong { get; set; }
    public string ThietBi { get; set; } = "";
}

public class FacilitySummaryDto
{
    public int TongDong { get; set; }
    public int TongSoLuong { get; set; }
    public int SoLuongDangDung { get; set; }
    public int SoLuongHong { get; set; }
    public int SoLuongTrongKho { get; set; }
    public int SoPhongCoThietBiHong { get; set; }
    public int SoPhongChuaKhaiBao { get; set; }
    public int HongQuaHan { get; set; }
    public int HongQuaHanNgay { get; set; }
    public List<FacilityStatusCountDto> TheoTinhTrang { get; set; } = new();
}

public class FacilityOverviewDto
{
    public DateTime CapNhatLuc { get; set; }
    public FacilitySummaryDto TongHop { get; set; } = new();
    public List<FacilityRoomIssueDto> PhongCanChuY { get; set; } = new();
    public List<string> PhongChuaKhaiBao { get; set; } = new();
    public List<FacilityManageItemDto> ThietBis { get; set; } = new();
}

public class FacilityHistoryEntryDto
{
    public DateTime ThoiGian { get; set; }
    public string NguoiThucHien { get; set; } = "";
    public string HanhDong { get; set; } = "";
    public string MoTaHanhDong { get; set; } = "";
    public string? ChiTiet { get; set; }
}
