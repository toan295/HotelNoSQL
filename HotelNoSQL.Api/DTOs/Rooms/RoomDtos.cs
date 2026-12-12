using System.ComponentModel.DataAnnotations;

namespace HotelNoSQL.Api.DTOs.Rooms;

public class RoomRequest
{
    [StringLength(9, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string TenPhong { get; set; } = null!;
    public int Tang { get; set; }
    public string MaLoai { get; set; } = null!;
    public string? TinhTrang { get; set; }

    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? GhiChu { get; set; }
}

public class RoomStatusRequest
{
    public string TinhTrang { get; set; } = null!;

    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? GhiChu { get; set; }

    [StringLength(5, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? TinhTrangCu { get; set; }
}

public class RoomDto
{
    public string MaPhong { get; set; } = null!;
    public string TenPhong { get; set; } = null!;
    public int Tang { get; set; }
    public string TinhTrang { get; set; } = null!;
    public string MaLoai { get; set; } = null!;
    public string TenLoaiPhong { get; set; } = null!;

    public DateTime? TinhTrangTuLuc { get; set; }
    public string? LyDoTinhTrang { get; set; }

    public string? KhachHienTai { get; set; }

    public string? KhachSapDen { get; set; }
    public DateOnly? NgayDonSapDen { get; set; }
    public string? MaPhieuDatSapDen { get; set; }


    public string? CanhBao { get; set; }
    public string? MucCanhBao { get; set; }
}

public class RoomStayDto
{
    public string HoTen { get; set; } = null!;
    public string? SoDT { get; set; }
    public string MaPhieuNhan { get; set; } = null!;
    public string? MaPhieuDat { get; set; }
    public DateOnly NgayNhan { get; set; }
    public DateOnly? NgayTraDuKien { get; set; }
    public int SoNguoi { get; set; }
}

public class RoomReservationDto
{
    public string MaPhieuDat { get; set; } = null!;
    public string HoTen { get; set; } = null!;
    public string? SoDT { get; set; }
    public DateOnly NgayDon { get; set; }
    public DateOnly NgayTra { get; set; }
    public string TrangThai { get; set; } = null!;
    public decimal TienCoc { get; set; }
}

public class RoomDetailDto
{
    public string MaPhong { get; set; } = null!;
    public string TenPhong { get; set; } = null!;
    public int Tang { get; set; }
    public string TenLoaiPhong { get; set; } = null!;
    public string TinhTrang { get; set; } = null!;
    public DateTime? TinhTrangTuLuc { get; set; }
    public string? LyDoTinhTrang { get; set; }
    public string? NguoiDoi { get; set; }
    public string? HoTenNguoiDoi { get; set; }
    public string? TinhTrangTruoc { get; set; }
    public RoomStayDto? KhachDangO { get; set; }
    public List<RoomReservationDto> DatPhongSapToi { get; set; } = new();
    public string? CanhBao { get; set; }
    public string? MucCanhBao { get; set; }

    public string ViecTiepTheo { get; set; } = "";
}
