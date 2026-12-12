using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HotelNoSQL.Api.Middlewares;

namespace HotelNoSQL.Api.DTOs.Stays;

public class ChangeRoomRequest
{
    public string MaPhongMoi { get; set; } = null!;
    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? GhiChu { get; set; }
}

public class ChangeRoomResultDto
{
    public string MaPhieuDoi { get; set; } = null!;
    public string MaPhieuNhan { get; set; } = null!;
    public string MaPhongCu { get; set; } = null!;
    public string MaPhongMoi { get; set; } = null!;
    public DateTime NgayDoi { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal ChenhLechGia { get; set; }

    public string TinhTrangPhongCu { get; set; } = null!;
    public string TinhTrangPhongMoi { get; set; } = null!;

    public string LoaiDoi { get; set; } = null!;
}

public class ChangeRoomPreviewDto
{
    public string MaPhieuNhan { get; set; } = null!;
    public string? MaPhieuDat { get; set; }
    public string? MaKhach { get; set; }
    public string? HoTenKhach { get; set; }
    public string MaPhongCu { get; set; } = null!;
    public string MaLoaiCu { get; set; } = null!;
    public string TenLoaiCu { get; set; } = null!;
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DonGiaCu { get; set; }
    public DateOnly NgayNhan { get; set; }
    public DateOnly? NgayTraDuKien { get; set; }
    public int SoDemConLai { get; set; }
    public int SoNguoi { get; set; }
    public string TrangThaiLuot { get; set; } = null!;

    public string? MaPhongMoi { get; set; }
    public string? MaLoaiMoi { get; set; }
    public string? TenLoaiMoi { get; set; }
    public string? TinhTrangPhongMoi { get; set; }
    public int SucChuaPhongMoi { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DonGiaBangGia { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DonGiaApDung { get; set; }
    public string? LoaiDoi { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal ChenhLechMoiDem { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal PhuThuNguoiCuMoiDem { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal PhuThuNguoiMoiMoiDem { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TacDongTong { get; set; }
    public bool CanLyDo { get; set; }
    public bool CoTheDoi { get; set; }
    public string? MaLoi { get; set; }
    public string? LyDoKhongDoi { get; set; }
    public string? HuongDan { get; set; }
    public List<string> CanhBao { get; set; } = new();
}

public class ExtendPreviewDto
{
    public string MaPhieuNhan { get; set; } = null!;
    public string MaPhong { get; set; } = null!;
    public string? HoTenKhach { get; set; }
    public DateOnly? NgayTraDuKienCu { get; set; }
    public DateOnly NgayTraMoi { get; set; }
    public int SoDemThem { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DonGia { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TienThemDuKien { get; set; }
    public bool CoTheGiaHan { get; set; }
    public string? MaLoi { get; set; }
    public string? LyDoKhongGiaHan { get; set; }
    public string? MaPhieuDatKeTiep { get; set; }
    public DateOnly? NgayToiDaGiaHan { get; set; }
}

public class ExtendStayRequest
{
    public DateOnly NgayTraMoi { get; set; }

    [StringLength(255, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? LyDo { get; set; }
}

public class ExtendStayResultDto
{
    public string MaPhieuNhan { get; set; } = null!;
    public string MaPhong { get; set; } = null!;
    public DateOnly? NgayTraDuKienCu { get; set; }
    public DateOnly NgayTraDuKienMoi { get; set; }
    public int SoDemThem { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal DonGia { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TienThemDuKien { get; set; }
}

public class CheckOutRequest
{
    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal? ConPhaiThuDaXem { get; set; }

    public bool ApDungPhuThuTreGio { get; set; }
}

public class FolioSummaryDto
{
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TienPhong { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal PhuThu { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TienDichVu { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TongCong { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TongKhuyenMai { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TienDaCoc { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal ConPhaiThu { get; set; }
}

public class FolioLineDto
{
    public string LoaiKhoanMuc { get; set; } = null!;
    public string MoTa { get; set; } = null!;
    public int SoLuong { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DonGia { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal ThanhTien { get; set; }
}

public class FolioDto
{
    public string MaPhieuNhan { get; set; } = null!;
    public FolioSummaryDto TongHopFolio { get; set; } = null!;
    public List<FolioLineDto> ChiTiet { get; set; } = new();
}

public class CheckOutResultDto
{
    public string MaPhieuNhan { get; set; } = null!;
    public string MaPhong { get; set; } = null!;
    public string TrangThai { get; set; } = null!;
    public string TinhTrangPhong { get; set; } = null!;

    public string? MaHoaDon { get; set; }

    public FolioSummaryDto TongHopFolio { get; set; } = null!;

    public DateTime ThoiGianTra { get; set; }
    public string? NguoiThucHien { get; set; }
    public int SoPhongConDangO { get; set; }
    public string? TrangThaiPhieuDat { get; set; }
    public string? TrangThaiHoaDon { get; set; }
    public int SoDemO { get; set; }
}

public class CheckOutConditionDto
{
    public string Ten { get; set; } = null!;
    public bool Dat { get; set; }
    public bool Chan { get; set; }
    public string? ChiTiet { get; set; }
}

public class CheckOutOtherRoomDto
{
    public string MaPhong { get; set; } = null!;
    public string TrangThai { get; set; } = null!;
    public DateOnly NgayNhan { get; set; }
    public DateOnly? NgayTra { get; set; }
    public string? GhiChu { get; set; }
}

public class CheckOutInfoDto
{
    public string MaPhieuNhan { get; set; } = null!;
    public string MaPhong { get; set; } = null!;
    public string TenLoaiPhong { get; set; } = null!;
    public string? MaPhieuDat { get; set; }
    public string? MaKhach { get; set; }
    public string? HoTenKhach { get; set; }
    public string? SoDTKhach { get; set; }
    public int SoNguoi { get; set; }
    public DateOnly NgayNhan { get; set; }
    public DateOnly? NgayTraDuKien { get; set; }
    public DateOnly HomNay { get; set; }
    public int SoDemO { get; set; }
    public string ThoiDiemTra { get; set; } = null!;
    public int SoNgayLech { get; set; }
    public string TrangThaiLuot { get; set; } = null!;
    public string? MaHoaDonDaCo { get; set; }
    public bool LaPhongCuoi { get; set; }
    public List<CheckOutOtherRoomDto> PhongKhac { get; set; } = new();

    public FolioSummaryDto TongHopFolio { get; set; } = null!;
    public List<FolioLineDto> ChiTiet { get; set; } = new();
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal PhuThuTreGioApDung { get; set; }
    public string GiaiThichConPhaiThu { get; set; } = null!;

    public List<CheckOutConditionDto> DieuKien { get; set; } = new();
    public bool DuocTra { get; set; }
    public string? LyDoKhongTra { get; set; }
    public List<string> CanhBao { get; set; } = new();
    public DateTime TinhLuc { get; set; }
}

public class StaySummaryDto
{
    public string MaPhieuNhan { get; set; } = null!;
    public string MaPhong { get; set; } = null!;
    public string? MaPhieuDat { get; set; }
    public string? MaKhach { get; set; }
    public string? HoTenKhach { get; set; }
    public string? SoDTKhach { get; set; }
    public string MaLoai { get; set; } = null!;
    public string TenLoai { get; set; } = null!;
    public DateOnly NgayNhan { get; set; }
    public DateOnly? NgayTra { get; set; }

    public DateOnly? NgayTraDuKien { get; set; }
    public int SoNguoi { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DonGia { get; set; }
    public string TrangThai { get; set; } = null!;
}
