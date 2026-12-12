using System.Globalization;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;

namespace HotelNoSQL.Api.Services;

public sealed record KiemTraKhuyenMai(string Ma, string Ten, bool Dat, string ChiTiet);

public static class PromotionRules
{
    private static string Tien(decimal x) => $"{Math.Round(x, 0, MidpointRounding.AwayFromZero).ToString("N0", CultureInfo.GetCultureInfo("vi-VN"))}đ";

    public static decimal CoSoTinh(KhuyenMai km, IEnumerable<(string MaLoai, decimal ThanhTien)> dong)
        => km.MaLoaiApDung is null ? dong.Sum(x => x.ThanhTien) : dong.Where(x => x.MaLoai == km.MaLoaiApDung).Sum(x => x.ThanhTien);

    public static decimal TinhTien(KhuyenMai km, IEnumerable<(string MaLoai, decimal ThanhTien)> dong)
        => BookingService.TinhKhuyenMai(km, CoSoTinh(km, dong));

    public static List<KiemTraKhuyenMai> DanhGia(KhuyenMai km, DateOnly ngayDat, int soDem, IReadOnlyCollection<(string MaLoai, decimal ThanhTien)> dong, bool tinhLuot, string? tenLoaiApDung = null)
    {
        var ds = new List<KiemTraKhuyenMai>();
        ds.Add(new("HOAT_DONG", "Chương trình đang hoạt động", !km.TamNgung,
            km.TamNgung ? $"Đang tạm ngưng{(string.IsNullOrWhiteSpace(km.LyDoTamNgung) ? "" : $": {km.LyDoTamNgung}")}." : "Không tạm ngưng."));
        var trongKy = ngayDat >= km.NgayBatDau && ngayDat <= km.NgayKetThuc;
        ds.Add(new("THOI_GIAN", "Ngày đặt nằm trong thời gian áp dụng", trongKy,
            $"Ngày đặt {ngayDat:dd/MM/yyyy}; chương trình áp dụng {km.NgayBatDau:dd/MM/yyyy} - {km.NgayKetThuc:dd/MM/yyyy}."));
        if (tinhLuot)
        {
            var conLuot = km.SoLuongGioiHan is null || km.SoLuongDaSuDung < km.SoLuongGioiHan;
            ds.Add(new("LUOT", "Còn lượt sử dụng", conLuot,
                km.SoLuongGioiHan is null ? "Không giới hạn lượt." : $"Đã dùng {km.SoLuongDaSuDung}/{km.SoLuongGioiHan} lượt."));
        }
        if (km.MaLoaiApDung is not null)
        {
            var co = dong.Any(x => x.MaLoai == km.MaLoaiApDung);
            ds.Add(new("PHAM_VI", "Có phòng thuộc loại được áp dụng", co,
                $"Chỉ áp dụng cho loại {tenLoaiApDung ?? km.MaLoaiApDung}; booking {(co ? "có" : "không có")} phòng loại này."));
        }
        if (km.SoDemToiThieu is { } minDem)
            ds.Add(new("SO_DEM", "Đủ số đêm tối thiểu", soDem >= minDem, $"Cần tối thiểu {minDem} đêm; booking ở {soDem} đêm."));
        if (km.TongTienToiThieu is { } minTien)
        {
            var coSo = CoSoTinh(km, dong);
            ds.Add(new("GIA_TRI", "Đủ giá trị tiền phòng tối thiểu", coSo >= minTien,
                $"Cần tiền phòng{(km.MaLoaiApDung is null ? "" : " thuộc phạm vi")} tối thiểu {Tien(minTien)}; booking có {Tien(coSo)}."));
        }
        return ds;
    }
}
