using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HotelNoSQL.Api.Middlewares;

namespace HotelNoSQL.Api.DTOs.Rooms;

public class RoomCatalogRowDto
{
    public string MaPhong { get; set; } = null!;
    public string TenPhong { get; set; } = null!;
    public int Tang { get; set; }
    public string MaLoai { get; set; } = null!;
    public string TenLoai { get; set; } = null!;
    public int SucChua { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DonGia { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal PhuThu { get; set; }
    public string TinhTrang { get; set; } = null!;
    public DateTime? TinhTrangTuLuc { get; set; }
    public string? LyDoTinhTrang { get; set; }
    public int SoDatPhongTuongLai { get; set; }
    public int SoLuotLuuTru { get; set; }
    public int SoCoSoVatChat { get; set; }
    public bool CoTheXoa { get; set; }
    public string? LyDoKhongXoa { get; set; }
    public bool CoTheDoiLoai { get; set; }
    public string? LyDoKhongDoiLoai { get; set; }
    public List<string> TinhTrangChoPhep { get; set; } = new();
}

public class RoomCatalogCountDto
{
    public string Ma { get; set; } = null!;
    public string Ten { get; set; } = null!;
    public int SoPhong { get; set; }
}

public class RoomCatalogDto
{
    public DateTime CapNhatLuc { get; set; }
    public int TongPhong { get; set; }
    public int SoTang { get; set; }
    public int SoLoaiPhong { get; set; }
    public int TongSucChua { get; set; }
    public int SoPhongBaoTri { get; set; }
    public int SoPhongCoKhach { get; set; }
    public int SoPhongKhaDung { get; set; }
    public List<RoomCatalogCountDto> TheoTang { get; set; } = new();
    public List<RoomCatalogCountDto> TheoLoai { get; set; } = new();
    public List<RoomCatalogCountDto> TheoTinhTrang { get; set; } = new();
    public int TongKhopLoc { get; set; }
    public List<RoomCatalogRowDto> Phong { get; set; } = new();
}

public class RoomCatalogQuery
{
    public string? Q { get; set; }
    public int? Tang { get; set; }
    public string? MaLoai { get; set; }
    public string? TinhTrang { get; set; }
    public string? SapXep { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 100;
}

public class BulkRoomRequest
{
    [Required] public List<string> TenPhongs { get; set; } = new();
    public int Tang { get; set; }
    [Required] public string MaLoai { get; set; } = null!;
    public string? TinhTrang { get; set; }
}

public class BulkRoomResultDto
{
    public int SoPhongDaTao { get; set; }
    public List<string> MaPhongs { get; set; } = new();
}
