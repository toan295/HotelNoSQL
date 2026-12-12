using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.Services;

public class PhieuChoQuaHanService : BackgroundService
{
    public const string HuyBoiHeThong = "HE_THONG";
    public const string LyDo = "Tự động hủy: quá ngày nhận phòng mà chưa đặt cọc";

    private readonly IServiceScopeFactory _scopes;
    private readonly IConfiguration _config;
    private readonly ILogger<PhieuChoQuaHanService> _logger;

    public PhieuChoQuaHanService(IServiceScopeFactory scopes, IConfiguration config, ILogger<PhieuChoQuaHanService> logger)
    {
        _scopes = scopes;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                if (_config.GetValue("Booking:TuHuyPhieuChoQuaHan", true))
                {
                    try
                    {
                        await using var scope = _scopes.CreateAsyncScope();
                        var soPhieu = await DonAsync(scope.ServiceProvider.GetRequiredService<HotelNoSQLDbContext>(), DateOnly.FromDateTime(DateTime.Now), ct: stoppingToken);
                        if (soPhieu > 0) _logger.LogInformation("Đã tự hủy {So} phiếu đặt phòng chưa đặt cọc và quá ngày nhận phòng.", soPhieu);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogError(ex, "Dọn phiếu chờ xác nhận quá hạn gặp lỗi");
                    }
                }
                await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public static async Task<int> DonAsync(HotelNoSQLDbContext context, DateOnly homNay, string? chiMaPhieu = null, CancellationToken ct = default)
    {
        var phieus = await context.PhieuDatPhongs
            .Include(x => x.ChiTietKhuyenMais)
            .Include(x => x.Khach).ThenInclude(k => k.TaiKhoan)
            .Where(x => x.TrangThai == TrangThaiPhieuDat.CHO_XAC_NHAN && x.NgayDonDuKien < homNay && x.PhieuNhanPhong == null
                        && (chiMaPhieu == null || x.MaPhieuDat == chiMaPhieu))
            .ToListAsync(ct);
        if (phieus.Count == 0) return 0;
        return await HuyTuDongAsync(context, phieus, LyDo, "TU_HUY_PHIEU_QUA_HAN", $"ngayDonDuKien={{0:yyyy-MM-dd}}; trangThai=CHO_XAC_NHAN->DA_HUY; lyDo={LyDo}", ct);
    }

    /// <summary>
    /// Hủy tự động các phiếu CHO_XAC_NHAN (hệ thống hủy, không hoàn/giữ cọc, trả lượt dùng khuyến mãi, hủy chuyển khoản đang chờ, ghi nhật ký).
    /// Dùng chung cho "quá ngày nhận phòng" và "hết hạn giữ phòng" (HoldExpiryService). {0} trong chiTietMau = ngày đón dự kiến.
    /// </summary>
    public static async Task<int> HuyTuDongAsync(HotelNoSQLDbContext context, IReadOnlyList<PhieuDatPhong> phieus, string lyDo, string hanhDong, string chiTietMau, CancellationToken ct = default)
    {
        var bayGio = DateTime.Now;
        foreach (var p in phieus)
        {
            p.TrangThai = TrangThaiPhieuDat.DA_HUY;
            p.NgayHuy = bayGio;
            p.LyDoHuy = lyDo;
            p.HuyBoi = HuyBoiHeThong;
            p.SoTienHoanCoc = 0m;
            p.TienCocGiuLai = 0m;

            var maPhieu = p.MaPhieuDat;
            if (context.Database.IsRelational())
            {
                foreach (var km in p.ChiTietKhuyenMais)
                {
                    var maKM = km.MaKM;
                    await context.KhuyenMais.Where(x => x.MaKM == maKM && x.SoLuongDaSuDung > 0)
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.SoLuongDaSuDung, x => x.SoLuongDaSuDung - 1), ct);
                }
                await context.GiaoDichChuyenKhoans
                    .Where(x => x.LoaiThamChieu == LoaiThamChieuThanhToan.DAT_COC && x.MaThamChieu == maPhieu && x.TrangThai == TrangThaiGiaoDichChuyenKhoan.CHO_THANH_TOAN)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.TrangThai, TrangThaiGiaoDichChuyenKhoan.DA_HUY), ct);
            }
            else // provider không hỗ trợ ExecuteUpdate (InMemory trong unit test): cập nhật qua tracker, cùng kết quả
            {
                foreach (var km in p.ChiTietKhuyenMais)
                    foreach (var k in await context.KhuyenMais.Where(x => x.MaKM == km.MaKM && x.SoLuongDaSuDung > 0).ToListAsync(ct)) k.SoLuongDaSuDung--;
                foreach (var g in await context.GiaoDichChuyenKhoans.Where(x => x.LoaiThamChieu == LoaiThamChieuThanhToan.DAT_COC && x.MaThamChieu == maPhieu && x.TrangThai == TrangThaiGiaoDichChuyenKhoan.CHO_THANH_TOAN).ToListAsync(ct))
                    g.TrangThai = TrangThaiGiaoDichChuyenKhoan.DA_HUY;
            }

            if (p.Khach.TaiKhoan is { } tk)
                context.NhatKyThaoTacs.Add(new NhatKyThaoTac
                {
                    MaTaiKhoan = tk.TenDN,
                    HanhDong = hanhDong,
                    DoiTuongTacDong = p.MaPhieuDat,
                    ThoiGian = bayGio,
                    ChiTiet = string.Format(chiTietMau, p.NgayDonDuKien)
                });
        }
        await context.SaveChangesAsync(ct);
        return phieus.Count;
    }
}
