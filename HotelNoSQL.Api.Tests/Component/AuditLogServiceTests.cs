using HotelNoSQL.Api.DTOs.Audit;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.Tests.Component;

public class AuditLogServiceTests
{
    private static readonly DateTime Moc = new(2026, 10, 15, 9, 0, 0);

    private static HotelNoSQLDbContext TaoContext()
        => new(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static async Task<HotelNoSQLDbContext> TaoDuLieuAsync()
    {
        var c = TaoContext();
        c.VaiTros.AddRange(new VaiTro { MaVaiTro = 1, TenVaiTro = "QUAN_LY" }, new VaiTro { MaVaiTro = 2, TenVaiTro = "LE_TAN" });
        c.NhanViens.Add(new NhanVien { MaNV = "NV01", HoTen = "Nguyễn Văn Quản", SoDT = "0900000001", ChucVu = "Quản lý", MaVaiTro = 1 });
        c.NhanViens.Add(new NhanVien { MaNV = "NV02", HoTen = "Trần Thị Tân", SoDT = "0900000002", ChucVu = "Lễ tân", MaVaiTro = 2 });
        c.TaiKhoans.Add(new TaiKhoan { TenDN = "quanly", MatKhau = "x", LoaiTaiKhoan = LoaiTaiKhoan.NHAN_VIEN, MaNV = "NV01" });
        c.TaiKhoans.Add(new TaiKhoan { TenDN = "letan", MatKhau = "x", LoaiTaiKhoan = LoaiTaiKhoan.NHAN_VIEN, MaNV = "NV02" });
        c.TaiKhoans.Add(new TaiKhoan { TenDN = "mo_coi", MatKhau = "x", LoaiTaiKhoan = LoaiTaiKhoan.NHAN_VIEN });
        c.NhatKyThaoTacs.AddRange(
            Dong("letan", "TAO_KHACH", "KH10", 0, "THANH_CONG", "hoTen=An"),
            Dong("letan", "NHAN_PHONG", "PN01", 1, "THANH_CONG", "phong=P101"),
            Dong("letan", "GET_/api/v1/audit-logs", null, 2, "TU_CHOI", null, "KHONG_CO_QUYEN"),
            Dong("quanly", "SUA_PHONG", "P101", 24, "THANH_CONG", "gia moi"),
            Dong("quanly", "HUY_DAT_PHONG", "BK01", 25, "THAT_BAI", "ly do", "PHIEU_DA_HUY"),
            Dong("mo_coi", "DANG_NHAP", null, 48, "THANH_CONG", null));
        await c.SaveChangesAsync();
        return c;
    }

    private static NhatKyThaoTac Dong(string tk, string hanhDong, string? doiTuong, int gioSau, string ketQua, string? chiTiet, string? maLoi = null)
        => new() { MaTaiKhoan = tk, HanhDong = hanhDong, DoiTuongTacDong = doiTuong, ThoiGian = Moc.AddHours(gioSau), KetQua = ketQua, ChiTiet = chiTiet, MaLoi = maLoi };

    private static AuditLogService TaoService(HotelNoSQLDbContext c) => new(c);


    [Fact]
    public async Task KhongLoc_TraTatCa_MoiNhatTruoc()
    {
        using var c = await TaoDuLieuAsync();
        var (items, total) = await TaoService(c).SearchAsync(new AuditLogQuery());
        Assert.Equal(6, total);
        Assert.Equal("DANG_NHAP", items[0].HanhDong);
        Assert.Equal("TAO_KHACH", items[^1].HanhDong);
        Assert.Equal(items.OrderByDescending(x => x.ThoiGian).Select(x => x.MaNhatKy), items.Select(x => x.MaNhatKy));
    }

    [Fact]
    public async Task LocTheoTaiKhoan_KhopChinhXac()
    {
        using var c = await TaoDuLieuAsync();
        var (items, total) = await TaoService(c).SearchAsync(new AuditLogQuery { TaiKhoan = "letan" });
        Assert.Equal(3, total);
        Assert.All(items, x => Assert.Equal("letan", x.TaiKhoan));
        Assert.Equal(0, (await TaoService(c).SearchAsync(new AuditLogQuery { TaiKhoan = "let" })).Total);
    }

    [Theory]
    [InlineData("THANH_CONG", 4)]
    [InlineData("thanh_cong", 4)]
    [InlineData("THAT_BAI", 1)]
    [InlineData("TU_CHOI", 1)]
    public async Task LocTheoKetQua(string ketQua, int mong)
    {
        using var c = await TaoDuLieuAsync();
        Assert.Equal(mong, (await TaoService(c).SearchAsync(new AuditLogQuery { KetQua = ketQua })).Total);
    }

    [Fact]
    public async Task LocTheoNgay_BaoGomCaHaiDauMut()
    {
        using var c = await TaoDuLieuAsync();
        var ngay = DateOnly.FromDateTime(Moc);
        var (_, mot) = await TaoService(c).SearchAsync(new AuditLogQuery { TuNgay = ngay, DenNgay = ngay });
        Assert.Equal(3, mot);
        var (_, hai) = await TaoService(c).SearchAsync(new AuditLogQuery { TuNgay = ngay, DenNgay = ngay.AddDays(1) });
        Assert.Equal(5, hai);
        var (_, tuongLai) = await TaoService(c).SearchAsync(new AuditLogQuery { TuNgay = ngay.AddDays(30) });
        Assert.Equal(0, tuongLai);
    }

    [Theory]
    [InlineData("KH10", "TAO_KHACH")]
    [InlineData("TAO_KHACH", "TAO_KHACH")]
    [InlineData("Nhận phòng theo phiếu đặt", "NHAN_PHONG")]
    [InlineData("gia moi", "SUA_PHONG")]
    public async Task TimTheoTuKhoa_DoiTuongHanhDongMoTaChiTiet(string q, string hanhDongMong)
    {
        using var c = await TaoDuLieuAsync();
        var (items, _) = await TaoService(c).SearchAsync(new AuditLogQuery { Q = q });
        Assert.Contains(items, x => x.HanhDong == hanhDongMong);
    }

    [Fact]
    public async Task TuKhoaKhongKhop_TraRong()
    {
        using var c = await TaoDuLieuAsync();
        var (items, total) = await TaoService(c).SearchAsync(new AuditLogQuery { Q = "zzz_khong_co" });
        Assert.Empty(items);
        Assert.Equal(0, total);
    }

    [Fact]
    public async Task KetHopNhieuBoLoc_LayGiaoCuaTatCa()
    {
        using var c = await TaoDuLieuAsync();
        var (items, total) = await TaoService(c).SearchAsync(new AuditLogQuery { TaiKhoan = "quanly", KetQua = "THAT_BAI", Q = "PHIEU" });
        Assert.Equal(0, total);
        Assert.Empty(items);
        var (ok, tong) = await TaoService(c).SearchAsync(new AuditLogQuery { TaiKhoan = "quanly", KetQua = "THAT_BAI", Q = "BK01" });
        Assert.Single(ok);
        Assert.Equal(1, tong);
    }


    [Fact]
    public async Task HienThiTenNguoiThucHien_VaMoTaHanhDong()
    {
        using var c = await TaoDuLieuAsync();
        var (items, _) = await TaoService(c).SearchAsync(new AuditLogQuery { PageSize = 200 });
        var tao = items.Single(x => x.HanhDong == "TAO_KHACH");
        Assert.Equal("Trần Thị Tân (NV02)", tao.NguoiThucHien);
        Assert.Equal("Tạo hồ sơ khách hàng", tao.MoTaHanhDong);
        Assert.Null(items.Single(x => x.TaiKhoan == "mo_coi").NguoiThucHien);
        Assert.Equal("Xem nhật ký hệ thống", items.Single(x => x.KetQua == "TU_CHOI").MoTaHanhDong);
        Assert.Equal("MA_LA", NhatKyMoTa.MoTaHanhDong("MA_LA"));
    }


    [Fact]
    public async Task PhanTrang_CacTrangKhongTrungVaDuTongSo()
    {
        using var c = await TaoDuLieuAsync();
        var s = TaoService(c);
        var t1 = await s.SearchAsync(new AuditLogQuery { Page = 1, PageSize = 4 });
        var t2 = await s.SearchAsync(new AuditLogQuery { Page = 2, PageSize = 4 });
        Assert.Equal(4, t1.Items.Count);
        Assert.Equal(2, t2.Items.Count);
        Assert.Equal(6, t1.Total);
        Assert.Equal(6, t2.Total);
        Assert.Empty(t1.Items.Select(x => x.MaNhatKy).Intersect(t2.Items.Select(x => x.MaNhatKy)));
        Assert.Empty((await s.SearchAsync(new AuditLogQuery { Page = 3, PageSize = 4 })).Items);
    }

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(-5, 1000, 6)]
    public async Task ThamSoPhanTrangNgoaiBien_DuocKep(int page, int pageSize, int soDongMong)
    {
        using var c = await TaoDuLieuAsync();
        var (items, total) = await TaoService(c).SearchAsync(new AuditLogQuery { Page = page, PageSize = pageSize });
        Assert.Equal(soDongMong, items.Count);
        Assert.Equal(6, total);
    }


    [Fact]
    public async Task TuNgayLonHonDenNgay_Nem400()
    {
        using var c = await TaoDuLieuAsync();
        var ex = await Assert.ThrowsAsync<ApiException>(() => TaoService(c).SearchAsync(
            new AuditLogQuery { TuNgay = new DateOnly(2026, 12, 1), DenNgay = new DateOnly(2026, 1, 1) }));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("KHOANG_NGAY_KHONG_HOP_LE", ex.Code);
    }

    [Theory]
    [InlineData("XYZ")]
    [InlineData("1")]
    [InlineData("THANH CONG")]
    public async Task KetQuaKhongHopLe_Nem400(string ketQua)
    {
        using var c = await TaoDuLieuAsync();
        var ex = await Assert.ThrowsAsync<ApiException>(() => TaoService(c).SearchAsync(new AuditLogQuery { KetQua = ketQua }));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("GIA_TRI_KHONG_HOP_LE", ex.Code);
    }


    [Fact]
    public void MoTaHanhDong_BietMaThiDich_LaMaThiTraLaiNguyenVan()
    {
        Assert.Equal("Tạo hồ sơ khách hàng", NhatKyMoTa.MoTaHanhDong("TAO_KHACH"));
        Assert.Equal("Tạo hồ sơ khách hàng", NhatKyMoTa.MoTaHanhDong("tao_khach"));
        Assert.Equal("MA_LA_HOAN_TOAN", NhatKyMoTa.MoTaHanhDong("MA_LA_HOAN_TOAN"));
    }

    [Fact]
    public void TimMaTheoMoTa_KhopMotPhan_KhongPhanBietHoaThuong()
    {
        Assert.Contains("TAO_KHACH", NhatKyMoTa.TimMaTheoMoTa("HỒ SƠ KHÁCH"));
        Assert.Empty(NhatKyMoTa.TimMaTheoMoTa("zzz_khong_co"));
    }

    [Fact]
    public void QuyenXemNhatKy_CoTrongDanhMuc_ChiQuanLyCoMacDinh()
    {
        Assert.Contains(Permissions.DanhMuc, x => x.TenQuyen == Permissions.XemNhatKy);
        Assert.Equal("XEM_NHAT_KY", Permissions.XemNhatKy);
        Assert.Contains(Permissions.XemNhatKy, Permissions.MacDinhTheoVaiTro["QUAN_LY"]);
        Assert.DoesNotContain(Permissions.XemNhatKy, Permissions.MacDinhTheoVaiTro["LE_TAN"]);
    }

    [Fact]
    public void ChiConHaiVaiTroNhanVien_QuanLyVaLeTan()
    {
        Assert.Equal(new[] { "LE_TAN", "QUAN_LY" }, Permissions.MacDinhTheoVaiTro.Keys.OrderBy(x => x));
        Assert.Equal(15, Permissions.DanhMuc.Count);
        Assert.Equal(Permissions.DanhMuc.Count, Permissions.DanhMuc.Select(x => x.TenQuyen).Distinct().Count());
    }
}
