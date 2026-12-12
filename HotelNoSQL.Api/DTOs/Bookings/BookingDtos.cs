using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HotelNoSQL.Api.Middlewares;

namespace HotelNoSQL.Api.DTOs.Bookings;

public class BookingRoomRequest
{
    public string MaLoai { get; set; } = null!;
    public int SoLuong { get; set; } = 1;
}

public class CreateBookingRequest
{
    public string LoaiDatPhong { get; set; } = null!;

    public string? MaKhach { get; set; }

    public DateOnly NgayDonDuKien { get; set; }
    public DateOnly NgayTraDuKien { get; set; }
    public List<BookingRoomRequest> PhongCanDat { get; set; } = new();

    public int? SoKhach { get; set; }

    public string? MaKhuyenMai { get; set; }

    public List<string>? MaKhuyenMais { get; set; }
}

public class HeldRoomDto
{
    public string MaPhong { get; set; } = null!;
    public string MaLoai { get; set; } = null!;
    public string TenLoai { get; set; } = "";

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal DonGiaApDung { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal ThanhTien { get; set; }
}

public class BookingDto
{
    public string MaPhieuDat { get; set; } = null!;
    public string MaKhach { get; set; } = null!;
    public string HoTenKhach { get; set; } = null!;
    public string LoaiDatPhong { get; set; } = null!;
    public string TrangThai { get; set; } = null!;

    public string NguonDat { get; set; } = null!;
    public DateTime NgayDat { get; set; }
    public DateOnly NgayDonDuKien { get; set; }
    public DateOnly NgayTraDuKien { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TienCoc { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TongTienDuKien { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TongKhuyenMai { get; set; }

    public int SoDem { get; set; }

    public int? SoKhach { get; set; }

    public int SoKhachVuotTieuChuan { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal PhuThuDuKien { get; set; }

    public DateTime? NgayHuy { get; set; }
    public string? LyDoHuy { get; set; }
    public string? HuyBoi { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal SoTienHoanCoc { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TienCocGiuLai { get; set; }

    public List<HeldRoomDto> PhongDaGiu { get; set; } = new();

    public List<CompanionDto> KhachDiCung { get; set; } = new();
}

public class CompanionDto
{
    public int MaKhachDiCung { get; set; }
    public string HoTen { get; set; } = null!;
    public string? CCCD { get; set; }
    public string? MaPhong { get; set; }
    public DateTime NgayThem { get; set; }
    public string? NguoiThem { get; set; }
}

public class AddCompanionRequest
{
    [StringLength(100, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string HoTen { get; set; } = null!;

    [StringLength(20, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? CCCD { get; set; }

    public string? MaPhong { get; set; }
}

public class BookingSummaryDto
{
    public string MaPhieuDat { get; set; } = null!;
    public string MaKhach { get; set; } = null!;
    public string HoTenKhach { get; set; } = null!;
    public string SoDTKhach { get; set; } = null!;
    public string LoaiDatPhong { get; set; } = null!;
    public string TrangThai { get; set; } = null!;
    public string NguonDat { get; set; } = null!;
    public DateTime NgayDat { get; set; }
    public DateOnly NgayDonDuKien { get; set; }
    public DateOnly NgayTraDuKien { get; set; }
    public int SoPhong { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TienCoc { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TongTienDuKien { get; set; }

    public DateTime? NgayHuy { get; set; }
    public string? LyDoHuy { get; set; }
    public string? HuyBoi { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal SoTienHoanCoc { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TienCocGiuLai { get; set; }

    public bool QuaHanChuaNhan { get; set; }

    public bool DaThuCoc { get; set; }
}

public class BookingListQuery
{
    public string? TrangThai { get; set; }

    public string? Nguon { get; set; }

    public string? LoaiDatPhong { get; set; }

    public bool? QuaHanChuaNhan { get; set; }

    public string? LocTheoNgay { get; set; }
    public DateOnly? TuNgay { get; set; }
    public DateOnly? DenNgay { get; set; }
    [StringLength(200, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? Q { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}


public class CheckInGuestInfo
{
    public string MaPhong { get; set; } = null!;
    [StringLength(20, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? CCCD { get; set; }
    public int SoNguoi { get; set; }
}

public class BookingCheckInRequest
{
    public bool NhanSom { get; set; }

    [StringLength(500, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? LyDo { get; set; }

    public List<string> PhongNhan { get; set; } = new();
    public List<CheckInGuestInfo> Khach { get; set; } = new();
}

public class WalkInCheckInRequest
{
    public string MaKhach { get; set; } = null!;

    public DateOnly? NgayTraDuKien { get; set; }

    public List<CheckInGuestInfo> Khach { get; set; } = new();
}

public class CheckedInRoomDto
{
    public string MaPhong { get; set; } = null!;
    public int SoNguoi { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal DonGia { get; set; }

    public string TinhTrangPhong { get; set; } = null!;
}

public class CheckInResultDto
{
    public string MaPhieuNhan { get; set; } = null!;
    public string? MaPhieuDat { get; set; }
    public string? TrangThaiPhieuDat { get; set; }
    public DateTime NgayNhan { get; set; }
    public string? NguoiThucHien { get; set; }
    public List<CheckedInRoomDto> PhongDaNhan { get; set; } = new();
}

public class CheckInInfoDto
{
    public string MaPhieuDat { get; set; } = null!;
    public string TrangThai { get; set; } = null!;
    public string MaKhach { get; set; } = null!;
    public string HoTenKhach { get; set; } = null!;
    public string SoDTKhach { get; set; } = null!;
    public string? CccdDaCo { get; set; }
    public bool ThieuCccd { get; set; }
    public string LoaiDatPhong { get; set; } = null!;
    public DateOnly NgayDonDuKien { get; set; }
    public DateOnly NgayTraDuKien { get; set; }
    public int SoDem { get; set; }
    public DateOnly HomNay { get; set; }
    public string ThoiDiem { get; set; } = null!;
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TongTienDuKien { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TienCoc { get; set; }
    public bool DaThuCoc { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal ConLaiDuKien { get; set; }
    public int SoKhachDiCung { get; set; }
    public string? MaPhieuNhan { get; set; }
    public bool NhanDuoc { get; set; }
    public string? LyDoKhongNhanDuoc { get; set; }
    public List<string> CanhBao { get; set; } = new();
    public List<CheckInRoomInfoDto> Phong { get; set; } = new();
}

public class CheckInRoomInfoDto
{
    public string MaPhong { get; set; } = null!;
    public string MaLoai { get; set; } = null!;
    public string TenLoai { get; set; } = null!;
    public string TinhTrang { get; set; } = null!;
    public bool DaNhan { get; set; }
    public bool NhanDuoc { get; set; }
    public string? LyDoKhongNhanDuoc { get; set; }
    public int SucChuaTieuChuan { get; set; }
    public int SucChuaToiDa { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DonGiaApDung { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal ThanhTien { get; set; }
}


public class CancelBookingRequest
{
    [StringLength(500, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? LyDo { get; set; }
}

public class DoiPhongDatRequest
{
    public string MaPhongCu { get; set; } = null!;

    public string? MaPhongMoi { get; set; }

    public string? MaLoaiMoi { get; set; }
}

public class BookingChangePreviewDto
{
    public string MaPhieuDat { get; set; } = null!;
    public string TrangThai { get; set; } = null!;
    public DateOnly NgayDonCu { get; set; }
    public DateOnly NgayTraCu { get; set; }
    public DateOnly NgayDonMoi { get; set; }
    public DateOnly NgayTraMoi { get; set; }
    public int SoDemCu { get; set; }
    public int SoDemMoi { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TongCu { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TongMoi { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal ChenhLech { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal KhuyenMaiCu { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal KhuyenMaiMoi { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TienCocCu { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TienCocMoi { get; set; }

    public bool DaThuCoc { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal CocLechSoVoiChuan { get; set; }

    public bool HuyMaQrChoCoc { get; set; }
    public List<BookingChangeRoomDto> Phongs { get; set; } = new();
}

public class BookingChangeRoomDto
{
    public string MaPhong { get; set; } = null!;
    public string MaLoai { get; set; } = null!;

    public string? DoiTuPhong { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal DonGiaCu { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal DonGiaMoi { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal ThanhTienCu { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal ThanhTienMoi { get; set; }
}

public class UpdateBookingRequest
{
    public DateOnly? NgayDonDuKien { get; set; }

    public DateOnly? NgayTraDuKien { get; set; }

    public List<DoiPhongDatRequest>? DoiPhong { get; set; }

    [StringLength(500, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? LyDo { get; set; }
}

public class NoShowRequest
{
    [StringLength(500, ErrorMessage = "{0} tối đa {1} ký tự.")]
    public string? LyDo { get; set; }
}

public class CancelBookingResultDto
{
    public string MaPhieuDat { get; set; } = null!;
    public string TrangThai { get; set; } = null!;
    public bool HoanCoc { get; set; }

    public bool DaThuCoc { get; set; }

    public int SoNgayConLai { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal SoTienHoan { get; set; }
}

public class BookingQuoteLineDto
{
    public string MaLoai { get; set; } = null!;
    public string TenLoai { get; set; } = null!;
    public int SoLuong { get; set; }
    public int SoPhongTrong { get; set; }
    public bool DuPhong { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal DonGiaBinhQuan { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal ThanhTienMotPhong { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal ThanhTien { get; set; }
}

public class BookingQuotePromotionDto
{
    public string MaKM { get; set; } = null!;
    public string TenKM { get; set; } = null!;
    public bool DuDieuKien { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TienGiam { get; set; }

    public string? LyDoKhongDat { get; set; }
}

public class BookingQuoteDto
{
    public int SoDem { get; set; }
    public bool DuPhong { get; set; }
    public List<BookingQuoteLineDto> Dong { get; set; } = new();
    public BookingQuotePromotionDto? KhuyenMai { get; set; }
    public List<BookingQuotePromotionDto> KhuyenMais { get; set; } = new();

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TongTien { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TongKhuyenMai { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TongSauKhuyenMai { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))]
    public decimal TienCoc { get; set; }
}

public class VacantRoomDto
{
    public string MaPhong { get; set; } = null!;
    public string TenPhong { get; set; } = null!;
    public int Tang { get; set; }
    public string MaLoai { get; set; } = null!;
    public string TenLoai { get; set; } = null!;

    [global::System.Text.Json.Serialization.JsonConverter(typeof(HotelNoSQL.Api.Middlewares.VndMoneyJsonConverter))]
    public decimal DonGia { get; set; }
    public string TinhTrang { get; set; } = null!;

    public bool NhanNgayDuoc { get; set; }
}
