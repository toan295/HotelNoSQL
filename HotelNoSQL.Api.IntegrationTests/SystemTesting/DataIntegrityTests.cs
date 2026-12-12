using System.Data.Common;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class DataIntegrityTests : SystemTestBase
{
    public DataIntegrityTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private async Task<List<string>> TruyVanSqlAsync(string sql)
    {
        return await DocCsdlAsync(async db =>
        {
            var ketQua = new List<string>();
            DbConnection conn = db.Database.GetDbConnection();
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                ketQua.Add(string.Join(" | ", Enumerable.Range(0, reader.FieldCount).Select(i => reader.IsDBNull(i) ? "NULL" : reader.GetValue(i).ToString())));
            return ketQua;
        });
    }

    private static void KhongViPham(string batBien, IReadOnlyCollection<string> viPham)
        => Assert.True(viPham.Count == 0, $"Vi phạm bất biến [{batBien}] — {viPham.Count} dòng:{Environment.NewLine}{string.Join(Environment.NewLine, viPham.Take(20))}");


    [Fact]
    public async Task Schema_TungCot_KhopModel_NullabilityVaDoDai()
    {
        var cotThat = (await TruyVanSqlAsync(
            "SELECT TABLE_NAME, COLUMN_NAME, IS_NULLABLE, ISNULL(CHARACTER_MAXIMUM_LENGTH, 0) FROM INFORMATION_SCHEMA.COLUMNS"))
            .Select(x => x.Split(" | "))
            .ToDictionary(x => $"{x[0]}.{x[1]}", x => (Nullable: x[2] == "YES", MaxLength: int.Parse(x[3])));

        var saiLech = await DocCsdlAsync(db =>
        {
            var loi = new List<string>();
            foreach (var entity in db.Model.GetEntityTypes())
            {
                var bang = entity.GetTableName()!;
                var id = StoreObjectIdentifier.Table(bang, entity.GetSchema());
                foreach (var p in entity.GetProperties())
                {
                    var cot = p.GetColumnName(id)!;
                    if (!cotThat.TryGetValue($"{bang}.{cot}", out var that)) { loi.Add($"{bang}.{cot}: THIẾU trên SQL Server"); continue; }
                    if (that.Nullable != p.IsColumnNullable(id)) loi.Add($"{bang}.{cot}: nullable model={p.IsColumnNullable(id)} db={that.Nullable}");
                    var maxModel = p.GetMaxLength();
                    if (maxModel is not null && that.MaxLength != maxModel) loi.Add($"{bang}.{cot}: maxLength model={maxModel} db={that.MaxLength}");
                }
            }
            return Task.FromResult(loi);
        });

        KhongViPham("cột model EF ↔ cột SQL Server", saiLech);
    }

    [Fact]
    public async Task Schema_MoiKhoaNgoaiDeuCoChiMuc()
    {
        var thieu = await TruyVanSqlAsync(@"
SELECT OBJECT_NAME(fkc.parent_object_id) + '.' + COL_NAME(fkc.parent_object_id, fkc.parent_column_id)
FROM sys.foreign_key_columns fkc
WHERE fkc.constraint_column_id = 1
  AND NOT EXISTS (SELECT 1 FROM sys.index_columns ic
                  WHERE ic.object_id = fkc.parent_object_id AND ic.column_id = fkc.parent_column_id AND ic.key_ordinal = 1)");
        KhongViPham("khóa ngoại thiếu chỉ mục", thieu);
    }


    [Fact]
    public async Task BatBien_TaiKhoanGanDungMotChuThe()
    {
        var viPham = await DocCsdlAsync(db => db.TaiKhoans
            .Where(x => (x.LoaiTaiKhoan == LoaiTaiKhoan.NHAN_VIEN && (x.MaNV == null || x.MaKhach != null))
                     || (x.LoaiTaiKhoan == LoaiTaiKhoan.KHACH_HANG && (x.MaKhach == null || x.MaNV != null)))
            .Select(x => $"{x.TenDN} loai={x.LoaiTaiKhoan} MaNV={x.MaNV} MaKhach={x.MaKhach}").ToListAsync());
        KhongViPham("tài khoản ↔ chủ thể", viPham);
    }

    [Fact]
    public async Task BatBien_SoDTKhachDuyNhat()
    {
        var viPham = await DocCsdlAsync(db => db.Khachs.GroupBy(x => x.SoDT).Where(g => g.Count() > 1)
            .Select(g => $"{g.Key} x{g.Count()}").ToListAsync());
        KhongViPham("SĐT khách duy nhất", viPham);
    }

    [Fact]
    public async Task BatBien_NhanVienKhongMangVaiTroKhachHang()
    {
        var viPham = await DocCsdlAsync(db => db.NhanViens.Where(x => x.VaiTro.TenVaiTro == "KHACH_HANG").Select(x => x.MaNV).ToListAsync());
        KhongViPham("nhân viên ≠ KHACH_HANG", viPham);
    }

    [Fact]
    public async Task BatBien_PhieuNhanLuonCoKhach_VaKhopPhieuDat()
    {
        var viPham = await DocCsdlAsync(db => db.PhieuNhanPhongs
            .Where(x => x.MaKhach == null || (x.PhieuDatPhong != null && x.PhieuDatPhong.MaKhach != x.MaKhach))
            .Select(x => $"{x.MaPhieuNhan} MaKhach={x.MaKhach} MaPhieuDat={x.MaPhieuDat} KhachPhieuDat={(x.PhieuDatPhong == null ? null : x.PhieuDatPhong.MaKhach)}")
            .ToListAsync());
        KhongViPham("phiếu nhận ↔ khách", viPham);
    }

    [Fact]
    public async Task BatBien_TinhTrangPhongKhopLuuTru()
    {
        var viPham = await DocCsdlAsync(async db =>
        {
            var loi = await db.Phongs
                .Select(p => new { p.MaPhong, p.TinhTrang, SoDangO = p.ChiTietPhieuNhans.Count(c => c.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O) })
                .Where(x => x.SoDangO > 1
                         || (x.SoDangO == 1 && x.TinhTrang != TinhTrangPhong.OC && x.TinhTrang != TinhTrangPhong.OD)
                         || (x.SoDangO == 0 && (x.TinhTrang == TinhTrangPhong.OC || x.TinhTrang == TinhTrangPhong.OD)))
                .ToListAsync();
            return loi.Select(x => $"{x.MaPhong} TinhTrang={x.TinhTrang} SoLuotDangO={x.SoDangO}").ToList();
        });
        KhongViPham("tình trạng phòng ↔ lượt lưu trú", viPham);
    }

    [Fact]
    public async Task BatBien_NgayTraKhopTrangThaiLuot()
    {
        var viPham = await DocCsdlAsync(db => db.ChiTietPhieuNhans
            .Where(x => (x.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O && x.NgayTra != null)
                     || (x.TrangThai == TrangThaiChiTietPhieuNhan.DA_TRA_PHONG && (x.NgayTra == null || x.NgayTra < x.NgayNhan)))
            .Select(x => $"{x.MaPhieuNhan}/{x.MaPhong} {x.TrangThai} nhan={x.NgayNhan} tra={x.NgayTra}").ToListAsync());
        KhongViPham("ngày trả ↔ trạng thái lượt", viPham);
    }

    [Fact]
    public async Task BatBien_TrangThaiPhieuDatKhopNhanPhong()
    {
        var viPham = await DocCsdlAsync(db => db.PhieuDatPhongs
            .Where(x => (x.TrangThai == TrangThaiPhieuDat.DA_NHAN_PHONG
                         && (x.PhieuNhanPhong == null || x.ChiTietPhieuDats.Any(ct => !x.PhieuNhanPhong.ChiTietPhieuNhans.Any(n => n.MaPhong == ct.MaPhong))))
                     || ((x.TrangThai == TrangThaiPhieuDat.CHO_XAC_NHAN || x.TrangThai == TrangThaiPhieuDat.DA_HUY || x.TrangThai == TrangThaiPhieuDat.KHONG_DEN)
                         && x.PhieuNhanPhong != null))
            .Select(x => $"{x.MaPhieuDat} {x.TrangThai} coPhieuNhan={x.PhieuNhanPhong != null}").ToListAsync());
        KhongViPham("trạng thái phiếu đặt ↔ nhận phòng", viPham);
    }

    [Fact]
    public async Task BatBien_ThanhTienPhieuDat_BangDonGiaNhanSoDem()
    {
        var viPham = await DocCsdlAsync(async db =>
        {
            var ds = await db.ChiTietPhieuDats
                .Select(x => new { x.MaPhieuDat, x.MaPhong, x.DonGiaApDung, x.ThanhTien, x.PhieuDatPhong.NgayDonDuKien, x.PhieuDatPhong.NgayTraDuKien })
                .ToListAsync();
            return ds.Where(x => x.ThanhTien != x.DonGiaApDung * (x.NgayTraDuKien.DayNumber - x.NgayDonDuKien.DayNumber))
                .Select(x => $"{x.MaPhieuDat}/{x.MaPhong} donGia={x.DonGiaApDung} dem={x.NgayTraDuKien.DayNumber - x.NgayDonDuKien.DayNumber} thanhTien={x.ThanhTien}")
                .ToList();
        });
        KhongViPham("thành tiền phiếu đặt", viPham);
    }

    [Fact]
    public async Task BatBien_HoaDonTuNhatQuan()
    {
        var viPham = await DocCsdlAsync(async db =>
        {
            var hoaDons = await db.HoaDons.Select(h => new
            {
                h.MaHD, h.MaPhieuNhan, h.TienPhong, h.TienDV, h.PhuThu, h.TienDaCoc, h.TienKhuyenMai, h.TongTien, h.TrangThaiThanhToan,
                DongPhong = h.ChiTietHoaDons.Where(c => c.LoaiKhoanMuc == LoaiKhoanMuc.TIEN_PHONG).Sum(c => (decimal?)c.ThanhTien) ?? 0,
                DongDV = h.ChiTietHoaDons.Where(c => c.LoaiKhoanMuc == LoaiKhoanMuc.DICH_VU).Sum(c => (decimal?)c.ThanhTien) ?? 0,
                DongPhuThu = h.ChiTietHoaDons.Where(c => c.LoaiKhoanMuc == LoaiKhoanMuc.PHU_THU).Sum(c => (decimal?)c.ThanhTien) ?? 0,
                DongKhuyenMai = -(h.ChiTietHoaDons.Where(c => c.LoaiKhoanMuc == LoaiKhoanMuc.KHUYEN_MAI).Sum(c => (decimal?)c.ThanhTien) ?? 0),
                TongDong = h.ChiTietHoaDons.Sum(c => (decimal?)c.ThanhTien) ?? 0,
                DaThu = h.ChiTietThanhToans.Sum(t => (decimal?)t.SoTien) ?? 0,
                ConDangO = h.PhieuNhanPhong.ChiTietPhieuNhans.Any(c => c.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O)
            }).ToListAsync();

            var loi = new List<string>();
            foreach (var h in hoaDons)
            {
                if (h.TienPhong != h.DongPhong || h.TienDV != h.DongDV || h.PhuThu != h.DongPhuThu)
                    loi.Add($"{h.MaHD}: tổng hợp ≠ dòng chi tiết (phòng {h.TienPhong}/{h.DongPhong}, DV {h.TienDV}/{h.DongDV}, phụ thu {h.PhuThu}/{h.DongPhuThu})");
                if (h.TienKhuyenMai != h.DongKhuyenMai)
                    loi.Add($"{h.MaHD}: TienKhuyenMai={h.TienKhuyenMai} ≠ tổng dòng khuyến mãi {h.DongKhuyenMai}");
                if (h.TongTien != Math.Max(0, h.TongDong - h.TienDaCoc))
                    loi.Add($"{h.MaHD}: TongTien={h.TongTien} ≠ max(0, tổng dòng {h.TongDong} − cọc {h.TienDaCoc})");
                if (h.DaThu > h.TongTien)
                    loi.Add($"{h.MaHD}: đã thu {h.DaThu} > TongTien {h.TongTien}");
                var trangThaiDung = h.DaThu >= h.TongTien ? TrangThaiThanhToan.DA_THANH_TOAN
                    : h.DaThu > 0 ? TrangThaiThanhToan.THANH_TOAN_MOT_PHAN : TrangThaiThanhToan.CHUA_THANH_TOAN;
                if (h.TrangThaiThanhToan != trangThaiDung)
                    loi.Add($"{h.MaHD}: TrangThai={h.TrangThaiThanhToan} nhưng đã thu {h.DaThu}/{h.TongTien} → phải là {trangThaiDung}");
                if (h.ConDangO)
                    loi.Add($"{h.MaHD}: lập hóa đơn khi phiếu nhận {h.MaPhieuNhan} còn lượt DANG_O");
            }
            loi.AddRange(hoaDons.GroupBy(h => h.MaPhieuNhan).Where(g => g.Count() > 1).Select(g => $"{g.Key}: {g.Count()} hóa đơn"));
            return loi;
        });
        KhongViPham("hóa đơn tự nhất quán", viPham);
    }

    [Fact]
    public async Task BatBien_LuotKhuyenMai()
    {
        var viPham = await DocCsdlAsync(async db =>
        {
            var ds = await db.KhuyenMais.Select(k => new
            {
                k.MaKM, k.SoLuongGioiHan, k.SoLuongDaSuDung,
                DangApDung = k.ChiTietKhuyenMais.Count(c => c.PhieuDatPhong.TrangThai != TrangThaiPhieuDat.DA_HUY)
            }).ToListAsync();
            return ds.Where(x => (x.SoLuongGioiHan != null && x.SoLuongDaSuDung > x.SoLuongGioiHan) || x.SoLuongDaSuDung < x.DangApDung)
                .Select(x => $"{x.MaKM} gioiHan={x.SoLuongGioiHan} daDung={x.SoLuongDaSuDung} dangApDung={x.DangApDung}").ToList();
        });
        KhongViPham("lượt khuyến mãi", viPham);
    }
}
