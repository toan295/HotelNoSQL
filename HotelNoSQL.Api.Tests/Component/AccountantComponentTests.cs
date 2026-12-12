using System.IO.Compression;
using System.Text;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Api.Services.Finance;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.Tests.Component;

public class AccountantComponentTests
{
    private static HotelNoSQLDbContext TaoContext() => new(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static readonly DateTime Moc = new(2026, 9, 15, 10, 0, 0);

    private static DichVu Dv(string ma, LoaiDoanhThuDichVu loai) => new() { MaDV = ma, TenDV = ma, GiaDV = 1, DonViTinh = "lần", LoaiDoanhThu = loai };

    private static HoaDon Hd(string ma, string luot, decimal phong, decimal dv, decimal phuThu, decimal coc, decimal tong, TrangThaiThanhToan tt = TrangThaiThanhToan.DA_THANH_TOAN)
        => new() { MaHD = ma, MaPhieuNhan = luot, MaNV = "NV01", NgayLap = Moc, TienPhong = phong, TienDV = dv, PhuThu = phuThu, TienDaCoc = coc, TongTien = tong, TrangThaiThanhToan = tt };

    private static ChiTietSuDungDV Ct(string luot, string dv, decimal tien) => new() { MaPhieuNhan = luot, MaDV = dv, SoLuong = 1, NgaySuDung = Moc, ThanhTien = tien };

    private static Task<List<DongDoanhThu>> TaiAsync(HotelNoSQLDbContext c) => InvoiceRevenue.TaiAsync(c, Moc.Date, Moc.Date.AddDays(1));


    [Fact]
    public async Task InvoiceRevenue_ChiaDichVuTheoNhomVaCongLaiDungTong()
    {
        await using var c = TaoContext();
        c.DichVus.AddRange(Dv("DV1", LoaiDoanhThuDichVu.DICH_VU), Dv("MB", LoaiDoanhThuDichVu.MINIBAR), Dv("GL", LoaiDoanhThuDichVu.GIAT_LA), Dv("KH", LoaiDoanhThuDichVu.KHAC));
        c.ChiTietSuDungDVs.AddRange(Ct("PN1", "DV1", 100_000), Ct("PN1", "MB", 50_000), Ct("PN1", "GL", 30_000), Ct("PN1", "KH", 20_000));
        c.HoaDons.Add(Hd("HD1", "PN1", 1_000_000, 200_000, 50_000, 0, 1_250_000));
        await c.SaveChangesAsync();

        var d = Assert.Single(await TaiAsync(c));
        Assert.Equal(1_250_000m, d.DoanhThu);
        Assert.Equal(1_000_000m, d.Phong);
        Assert.Equal(50_000m, d.Minibar);
        Assert.Equal(30_000m, d.GiatLa);
        Assert.Equal(100_000m, d.DichVu);
        Assert.Equal(20_000m + 50_000m, d.Khac);
        Assert.Equal(0m, d.GiamGia);
        Assert.Equal(d.DoanhThu, d.Phong + d.DichVu + d.Minibar + d.GiatLa + d.Khac - d.GiamGia);
    }

    [Fact]
    public async Task InvoiceRevenue_CocLamDoanhThuLonHonTienConPhaiTra_VaGiamGiaTachRieng()
    {
        await using var c = TaoContext();
        c.HoaDons.Add(Hd("HD1", "PN1", 1_000_000, 0, 0, 500_000, 400_000));
        await c.SaveChangesAsync();

        var d = Assert.Single(await TaiAsync(c));
        Assert.Equal(900_000m, d.DoanhThu);
        Assert.Equal(100_000m, d.GiamGia);
        Assert.Equal(d.DoanhThu, d.Phong + d.DichVu + d.Minibar + d.GiatLa + d.Khac - d.GiamGia);
    }

    [Fact]
    public async Task InvoiceRevenue_CocGiuLaiLonHonTongTien_PhanDuVaoNhomKhacKhongLamLechTong()
    {
        await using var c = TaoContext();
        c.HoaDons.Add(Hd("HD1", "PN1", 500_000, 0, 0, 600_000, 0));
        await c.SaveChangesAsync();

        var d = Assert.Single(await TaiAsync(c));
        Assert.Equal(600_000m, d.DoanhThu);
        Assert.Equal(0m, d.GiamGia);
        Assert.Equal(100_000m, d.Khac);
        Assert.Equal(d.DoanhThu, d.Phong + d.DichVu + d.Minibar + d.GiatLa + d.Khac - d.GiamGia);
    }

    [Fact]
    public async Task InvoiceRevenue_NhieuHoaDonCungLuotO_TongCacNhomVanBangDungTienDichVuCuaTungHoaDon()
    {
        await using var c = TaoContext();
        c.DichVus.AddRange(Dv("MB", LoaiDoanhThuDichVu.MINIBAR), Dv("DV1", LoaiDoanhThuDichVu.DICH_VU));
        c.ChiTietSuDungDVs.AddRange(Ct("PN1", "MB", 100_000), Ct("PN1", "DV1", 200_000));
        c.HoaDons.Add(Hd("HD1", "PN1", 0, 100_000, 0, 0, 100_000));
        c.HoaDons.Add(Hd("HD2", "PN1", 0, 200_000, 0, 0, 200_000));
        await c.SaveChangesAsync();

        var kq = await TaiAsync(c);
        Assert.Equal(2, kq.Count);
        foreach (var d in kq) Assert.Equal(d.DoanhThu, d.Phong + d.DichVu + d.Minibar + d.GiatLa + d.Khac - d.GiamGia);
        Assert.Equal(300_000m, kq.Sum(x => x.DoanhThu));
        Assert.Equal(100_000m, kq.Sum(x => x.Minibar));
    }

    [Fact]
    public async Task InvoiceRevenue_BoQuaHoaDonChuaThuVaNgoaiKy()
    {
        await using var c = TaoContext();
        c.HoaDons.Add(Hd("HD1", "PN1", 500_000, 0, 0, 0, 500_000, TrangThaiThanhToan.CHUA_THANH_TOAN));
        c.HoaDons.Add(Hd("HD2", "PN2", 500_000, 0, 0, 0, 500_000, TrangThaiThanhToan.THANH_TOAN_MOT_PHAN));
        var ngoaiKy = Hd("HD3", "PN3", 500_000, 0, 0, 0, 500_000);
        ngoaiKy.NgayLap = Moc.AddDays(5);
        c.HoaDons.Add(ngoaiKy);
        await c.SaveChangesAsync();

        Assert.Equal("HD2", Assert.Single(await TaiAsync(c)).MaHD);
        Assert.Empty(await InvoiceRevenue.TaiAsync(TaoContext(), Moc.Date, Moc.Date.AddDays(1)));
    }


    private static BangBaoCao Bang()
    {
        var b = new BangBaoCao
        {
            TieuDe = "Báo cáo thử",
            PhuDe = "Kỳ báo cáo: 01/09/2026 - 30/09/2026",
            Cot = [new("Khách"), new("Số tiền", KieuCot.Tien), new("Ngày", KieuCot.Ngay), new("Ghi chú")]
        };
        b.ThemDong("Nguyễn Văn A", 1_500_000m, new DateOnly(2026, 9, 1), "bình thường");
        b.ThemDong("Trần, \"Thị\" B", -250_000m, new DateOnly(2026, 9, 2), "=HYPERLINK(\"http://x\")");
        b.ThemDong("Lê C", 0m, new DateOnly(2026, 9, 3), "+cmd|' /C calc'!A0");
        b.ThemDong("Âm số", 10m, new DateOnly(2026, 9, 4), "-5");
        b.ThemDong("Xuống\ndòng", 1m, new DateOnly(2026, 9, 5), "@SUM(A1)");
        b.Tong = ["Tổng", 1_250_011m, null, null];
        return b;
    }

    [Fact]
    public void ToXlsx_LaZipHopLe_CoSheetVaDuLieuDaThoatXml()
    {
        var bytes = BaoCaoWriter.ToXlsx(Bang());
        Assert.Equal((byte)'P', bytes[0]);
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        var ten = zip.Entries.Select(e => e.FullName).ToList();
        Assert.Contains("[Content_Types].xml", ten);
        Assert.Contains("xl/workbook.xml", ten);
        var sheet = ten.Single(x => x.StartsWith("xl/worksheets/sheet"));
        string Doc(string n) { using var r = new StreamReader(zip.GetEntry(n)!.Open()); return r.ReadToEnd(); }
        var xml = Doc(sheet);
        var doc = System.Xml.Linq.XDocument.Parse(xml);
        Assert.NotNull(doc.Root);
        var chung = ten.Contains("xl/sharedStrings.xml") ? Doc("xl/sharedStrings.xml") : xml;
        Assert.Contains("Nguyễn Văn A", xml + chung);
        foreach (var f in ten.Where(x => x.EndsWith(".xml") || x.EndsWith(".rels"))) System.Xml.Linq.XDocument.Parse(Doc(f));
    }

    [Fact]
    public void ToPdf_BatDauBangChuKyPdf_VaBangRongVanXuatDuoc()
    {
        var pdf = BaoCaoWriter.ToPdf(Bang());
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.True(pdf.Length > 1_000);

        var rong = new BangBaoCao { TieuDe = "Rỗng", Cot = [new("A"), new("B", KieuCot.Tien)] };
        var pdfRong = BaoCaoWriter.ToPdf(rong);
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(pdfRong, 0, 4));
    }

    [Fact]
    public void BangBaoCao_ThemDongSaiSoCot_NemLoi()
        => Assert.Throws<InvalidOperationException>(() => new BangBaoCao { TieuDe = "x", Cot = [new("A")] }.ThemDong("1", "2"));
}
