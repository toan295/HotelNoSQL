using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

public class AuditLogDto
{
    public long MaNhatKy { get; set; }
    public DateTime ThoiGian { get; set; }
    public string MaTaiKhoan { get; set; } = "";
    public string HanhDong { get; set; } = "";
    public string? DoiTuongTacDong { get; set; }
    public string? ChiTiet { get; set; }
    public string KetQua { get; set; } = "";
    public string? MaLoi { get; set; }
    public string TaiKhoan => MaTaiKhoan;
    public string Nhom { get; set; } = "KHAC";
    public string MoTaHanhDong { get; set; } = "";
    public string? HoTenNguoiThucHien { get; set; }
    public string? MaNguoiThucHien { get; set; }
    public string? VaiTro { get; set; }
}

public static class NhatKyTruyVan
{
    private static readonly Dictionary<string, string[]> Nhoms = new()
    {
        ["PHAN_QUYEN"] = new[] { "VAI_TRO", "PHAN_QUYEN", "NHAN_VIEN", "TAI_KHOAN" },
        ["DAT_PHONG"] = new[] { "DAT_PHONG", "NHAN_PHONG", "KHONG_DEN", "XAC_NHAN_COC", "KHACH_DI_CUNG" },
        ["THANH_TOAN"] = new[] { "THANH_TOAN", "HOA_DON", "TRA_PHONG", "CHUYEN_KHOAN" },
        ["HE_THONG"] = new[] { "system/backups", "SAO_LUU", "PHUC_HOI", "DANG_NHAP", "DANG_XUAT" }
    };

    public static async Task<List<AuditLogDto>> LocAsync(HotelNoSQLDbContext db, string query)
    {
        var kv = query.Split('&', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('=', 2)).Where(x => x.Length == 2)
            .ToDictionary(x => x[0], x => Uri.UnescapeDataString(x[1]), StringComparer.OrdinalIgnoreCase);
        var q = db.NhatKyThaoTacs.AsNoTracking().AsQueryable();
        if (kv.TryGetValue("q", out var tuKhoa) && tuKhoa.Length > 0)
            q = q.Where(x => x.HanhDong.Contains(tuKhoa) || (x.ChiTiet != null && x.ChiTiet.Contains(tuKhoa)) || (x.DoiTuongTacDong != null && x.DoiTuongTacDong.Contains(tuKhoa)));
        if (kv.TryGetValue("taiKhoan", out var tk) && tk.Length > 0) q = q.Where(x => x.MaTaiKhoan == tk);
        if (kv.TryGetValue("ketQua", out var kq) && kq.Length > 0) q = q.Where(x => x.KetQua == kq);
        if (kv.TryGetValue("tuNgay", out var tu) && DateTime.TryParse(tu, out var t1)) q = q.Where(x => x.ThoiGian >= t1.Date);
        if (kv.TryGetValue("denNgay", out var den) && DateTime.TryParse(den, out var t2)) q = q.Where(x => x.ThoiGian < t2.Date.AddDays(1));
        var ds = await q.OrderByDescending(x => x.ThoiGian).ThenByDescending(x => x.MaNhatKy).Take(500).ToListAsync();
        if (kv.TryGetValue("nhom", out var nhom) && Nhoms.TryGetValue(nhom, out var tuKhoaNhom))
            ds = ds.Where(x => tuKhoaNhom.Any(k => x.HanhDong.Contains(k))).ToList();
        var tenDN = ds.Select(x => x.MaTaiKhoan).Distinct().ToList();
        var nguoi = await db.TaiKhoans.AsNoTracking().Where(x => tenDN.Contains(x.TenDN))
            .Select(x => new { x.TenDN, HoTen = x.NhanVien != null ? x.NhanVien.HoTen : x.Khach != null ? x.Khach.HoTen : null,
                Ma = x.NhanVien != null ? x.NhanVien.MaNV : x.Khach != null ? x.Khach.MaKhach : null,
                VaiTro = x.NhanVien != null ? x.NhanVien.VaiTro.TenVaiTro : "KHACH_HANG" }).ToDictionaryAsync(x => x.TenDN);
        return ds.Select(x =>
        {
            nguoi.TryGetValue(x.MaTaiKhoan, out var n);
            return new AuditLogDto
            {
                MaNhatKy = x.MaNhatKy, ThoiGian = x.ThoiGian, MaTaiKhoan = x.MaTaiKhoan, HanhDong = x.HanhDong, DoiTuongTacDong = x.DoiTuongTacDong,
                ChiTiet = x.ChiTiet, KetQua = x.KetQua, MaLoi = x.MaLoi,
                Nhom = Nhoms.FirstOrDefault(k => k.Value.Any(w => x.HanhDong.Contains(w))).Key ?? "KHAC",
                MoTaHanhDong = HotelNoSQL.Api.Services.NhatKyMoTa.MoTaHanhDong(x.HanhDong),
                HoTenNguoiThucHien = n?.HoTen, MaNguoiThucHien = n?.Ma, VaiTro = n?.VaiTro
            };
        }).ToList();
    }
}
