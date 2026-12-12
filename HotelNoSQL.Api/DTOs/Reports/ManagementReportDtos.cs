using System.Text.Json.Serialization;
using HotelNoSQL.Api.Middlewares;

namespace HotelNoSQL.Api.DTOs.Reports;



public class PeriodKpiDto
{
    public DateOnly TuNgay { get; set; }
    public DateOnly DenNgay { get; set; }
    public int SoNgay { get; set; }
    public int TongSoPhong { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DoanhThu { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DoanhThuPhong { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DoanhThuDichVu { get; set; }

    public int SoDemPhongBan { get; set; }
    public int SoDemPhongKhaDung { get; set; }

    public decimal CongSuatPhanTram { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal Adr { get; set; }

    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal RevPar { get; set; }

    public int SoDatPhongMoi { get; set; }
    public int SoHuy { get; set; }
    public int SoKhongDen { get; set; }
    public decimal TyLeHuyPhanTram { get; set; }
    public decimal TyLeKhongDenPhanTram { get; set; }
    public int SoCheckIn { get; set; }
    public int SoCheckOut { get; set; }
}

public class PeriodDeltaDto
{
    public decimal? DoanhThu { get; set; }
    public decimal? DoanhThuPhong { get; set; }
    public decimal? CongSuat { get; set; }
    public decimal? Adr { get; set; }
    public decimal? RevPar { get; set; }
    public decimal? SoDatPhongMoi { get; set; }
}

public class SeriesPointDto
{
    public DateOnly Ngay { get; set; }
    public string Nhan { get; set; } = null!;
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DoanhThu { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DoanhThuPhong { get; set; }
    public decimal CongSuatPhanTram { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal Adr { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal RevPar { get; set; }
    public int SoDatPhongMoi { get; set; }
}

public class OverviewReportDto
{
    public DateTime CapNhatLuc { get; set; }
    public PeriodKpiDto KyNay { get; set; } = new();
    public PeriodKpiDto KyTruoc { get; set; } = new();
    public PeriodDeltaDto ThayDoi { get; set; } = new();

    public string NhomTheo { get; set; } = "NGAY";
    public List<SeriesPointDto> ChuoiKyNay { get; set; } = new();
    public List<SeriesPointDto> ChuoiKyTruoc { get; set; } = new();
}


public class RevenueSliceDto
{
    public string Ma { get; set; } = null!;
    public string Ten { get; set; } = null!;
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DoanhThu { get; set; }

    public int SoLuong { get; set; }
    public decimal TyTrongPhanTram { get; set; }
}

public class RevenueBreakdownDto
{
    public DateOnly TuNgay { get; set; }
    public DateOnly DenNgay { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TongDoanhThu { get; set; }
    public List<RevenueDayDto> TheoNgay { get; set; } = new();
    public List<RevenueSliceDto> TheoThang { get; set; } = new();

    public List<RevenueSliceDto> TheoLoaiPhong { get; set; } = new();

    public List<RevenueSliceDto> TheoNguonDat { get; set; } = new();

    public List<RevenueSliceDto> TheoDichVu { get; set; } = new();

    public List<RevenueSliceDto> TheoHinhThucThanhToan { get; set; } = new();

    public List<RevenueSliceDto> TheoHinhThucGomCoc { get; set; } = new();

    public List<RevenueSliceDto> TheoLoaiDoanhThu { get; set; } = new();

    public List<RevenueSliceDto> TheoTuan { get; set; } = new();
    public List<RevenueSliceDto> TheoQuy { get; set; } = new();
    public List<RevenueSliceDto> TheoNam { get; set; } = new();

    public List<RevenueSliceDto> TheoPhong { get; set; } = new();
    public List<RevenueSliceDto> TheoTang { get; set; } = new();
}



public class BookingCountDto
{
    public string Ma { get; set; } = null!;
    public string Ten { get; set; } = null!;
    public int SoLuong { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal GiaTri { get; set; }
}

public class BookingReportDto
{
    public DateOnly TuNgay { get; set; }
    public DateOnly DenNgay { get; set; }
    public int TongSoPhieu { get; set; }
    public List<BookingCountDto> TheoTrangThai { get; set; } = new();
    public List<BookingCountDto> TheoNguon { get; set; } = new();
    public List<BookingCountDto> TheoLoai { get; set; } = new();
    public int SoPhieuDoan { get; set; }
    public int SoPhongDoan { get; set; }
    public decimal TyLeHuyPhanTram { get; set; }
    public decimal TyLeKhongDenPhanTram { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TongCocHoan { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TongCocGiuLai { get; set; }

    public int ChoXuLyKhongDen { get; set; }
    public List<CancellationRowDto> HuyGanDay { get; set; } = new();
}

public class CancellationRowDto
{
    public string MaPhieuDat { get; set; } = null!;
    public string HoTenKhach { get; set; } = null!;
    public string TrangThai { get; set; } = null!;
    public DateTime? NgayHuy { get; set; }
    public string? LyDoHuy { get; set; }
    public string? HuyBoi { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TienCoc { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal SoTienHoanCoc { get; set; }
}


public class DebtRowDto
{
    public string MaHD { get; set; } = null!;
    public string? HoTenKhach { get; set; }

    public string? MaPhieuDat { get; set; }
    public string? MaKhach { get; set; }
    public DateTime NgayLap { get; set; }
    public int SoNgayNo { get; set; }

    public bool QuaHan { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TongTien { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal DaThanhToan { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal ConNo { get; set; }
    public string NhomTuoiNo { get; set; } = null!;
}

public class DebtGroupDto
{
    public string Ma { get; set; } = null!;
    public string? HoTenKhach { get; set; }
    public int SoHoaDon { get; set; }
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal ConNo { get; set; }
    public int SoNgayNoLonNhat { get; set; }
}

public class DebtReportDto
{
    [JsonConverter(typeof(VndMoneyJsonConverter))] public decimal TongConNo { get; set; }
    public int SoHoaDon { get; set; }
    public List<RevenueSliceDto> TheoNhomTuoiNo { get; set; } = new();
    public List<DebtRowDto> ChiTiet { get; set; } = new();

    public List<DebtGroupDto> TheoKhach { get; set; } = new();

    public List<DebtGroupDto> TheoDatPhong { get; set; } = new();
}
