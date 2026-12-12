using HotelNoSQL.Domain;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Infrastructure;

public class HotelNoSQLDbContext : DbContext
{
    public HotelNoSQLDbContext(DbContextOptions<HotelNoSQLDbContext> options) : base(options)
    {
    }

    public DbSet<VaiTro> VaiTros => Set<VaiTro>();
    public DbSet<Quyen> Quyens => Set<Quyen>();
    public DbSet<VaiTroQuyen> VaiTroQuyens => Set<VaiTroQuyen>();
    public DbSet<NhanVien> NhanViens => Set<NhanVien>();
    public DbSet<TaiKhoan> TaiKhoans => Set<TaiKhoan>();
    public DbSet<Khach> Khachs => Set<Khach>();

    public DbSet<LoaiPhong> LoaiPhongs => Set<LoaiPhong>();
    public DbSet<Phong> Phongs => Set<Phong>();
    public DbSet<LichSuTinhTrangPhong> LichSuTinhTrangPhongs => Set<LichSuTinhTrangPhong>();
    public DbSet<CoSoVatChat> CoSoVatChats => Set<CoSoVatChat>();

    public DbSet<PhieuDatPhong> PhieuDatPhongs => Set<PhieuDatPhong>();
    public DbSet<ChiTietPhieuDat> ChiTietPhieuDats => Set<ChiTietPhieuDat>();
    public DbSet<GiaDemDatPhong> GiaDemDatPhongs => Set<GiaDemDatPhong>();
    public DbSet<PhieuNhanPhong> PhieuNhanPhongs => Set<PhieuNhanPhong>();
    public DbSet<ChiTietPhieuNhan> ChiTietPhieuNhans => Set<ChiTietPhieuNhan>();
    public DbSet<PhieuDoiPhong> PhieuDoiPhongs => Set<PhieuDoiPhong>();

    public DbSet<DichVu> DichVus => Set<DichVu>();
    public DbSet<ChiTietSuDungDV> ChiTietSuDungDVs => Set<ChiTietSuDungDV>();
    public DbSet<ChiTietDichVu> ChiTietDichVus => Set<ChiTietDichVu>();

    public DbSet<KhuyenMai> KhuyenMais => Set<KhuyenMai>();
    public DbSet<ChiTietKhuyenMai> ChiTietKhuyenMais => Set<ChiTietKhuyenMai>();

    public DbSet<HoaDon> HoaDons => Set<HoaDon>();
    public DbSet<ChiTietHoaDon> ChiTietHoaDons => Set<ChiTietHoaDon>();
    public DbSet<ChiTietThanhToan> ChiTietThanhToans => Set<ChiTietThanhToan>();

    public DbSet<NhatKyThaoTac> NhatKyThaoTacs => Set<NhatKyThaoTac>();
    public DbSet<LichSuSaoLuu> LichSuSaoLuus => Set<LichSuSaoLuu>();

    public DbSet<KhachDiCung> KhachDiCungs => Set<KhachDiCung>();

    public DbSet<YeuCauDatLaiMatKhau> YeuCauDatLaiMatKhaus => Set<YeuCauDatLaiMatKhau>();

    public DbSet<GiaoDichChuyenKhoan> GiaoDichChuyenKhoans => Set<GiaoDichChuyenKhoan>();
    public DbSet<ThongBaoNganHang> ThongBaoNganHangs => Set<ThongBaoNganHang>();

    public DbSet<CauHoiThuongGap> CauHoiThuongGaps => Set<CauHoiThuongGap>();

    public DbSet<SearchOutbox> SearchOutboxes => Set<SearchOutbox>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HotelNoSQLDbContext).Assembly);
    }
}
