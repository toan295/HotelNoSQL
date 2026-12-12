using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.NoSql;

/// <summary>
/// Tự hủy phiếu CHO_XAC_NHAN hết hạn giữ phòng (ZSET holds:expiry). Tái sử dụng PhieuChoQuaHanService.HuyTuDongAsync.
/// Redis tắt → vòng đó không làm gì (IHotelRedis trả rỗng). Idempotent: chạy lại nhiều lần không hủy trùng.
/// </summary>
public class HoldExpiryService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IHotelRedis _redis;
    private readonly RedisOptions _options;
    private readonly ILogger<HoldExpiryService> _logger;

    public HoldExpiryService(IServiceScopeFactory scopes, IHotelRedis redis, IOptions<RedisOptions> options, ILogger<HoldExpiryService> logger)
    {
        _scopes = scopes;
        _redis = redis;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                if (_options.Enabled && _options.HoldEnabled)
                {
                    try
                    {
                        await using var scope = _scopes.CreateAsyncScope();
                        var so = await DonAsync(scope.ServiceProvider.GetRequiredService<HotelNoSQLDbContext>(), _redis, DateTimeOffset.Now, _options.HoldMinutes, stoppingToken);
                        if (so > 0) _logger.LogInformation("Đã tự hủy {So} phiếu hết hạn giữ phòng {Phut} phút mà chưa đặt cọc.", so, _options.HoldMinutes);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogWarning(ex, "Quét hold hết hạn gặp lỗi, thử lại vòng sau");
                    }
                }
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>Xử lý các hold đến hạn; trả về số phiếu thực sự bị hủy.</summary>
    public static async Task<int> DonAsync(HotelNoSQLDbContext context, IHotelRedis redis, DateTimeOffset bayGio, int holdMinutes, CancellationToken ct = default)
    {
        var maHetHan = await redis.GetExpiredHoldsAsync(bayGio);
        var daHuy = 0;
        var laSqlServer = context.Database.IsSqlServer();
        foreach (var ma in maHetHan)
        {
            context.ChangeTracker.Clear();
            await using var tx = laSqlServer ? await context.Database.BeginTransactionAsync(ct) : null;

            // Khóa dòng (UPDLOCK) để không đè lên xác nhận cọc đang chạy song song.
            var query = laSqlServer
                ? context.PhieuDatPhongs.FromSql($"SELECT * FROM PhieuDatPhongs WITH (UPDLOCK, HOLDLOCK) WHERE MaPhieuDat = {ma}")
                : context.PhieuDatPhongs.Where(x => x.MaPhieuDat == ma);
            var phieu = await query
                .Include(x => x.ChiTietKhuyenMais)
                .Include(x => x.Khach).ThenInclude(k => k.TaiKhoan)
                .Include(x => x.PhieuNhanPhong)
                .FirstOrDefaultAsync(x => x.MaPhieuDat == ma, ct);

            // Không còn phiếu / đã xử lý (cọc, nhận phòng, hủy...) → chỉ dọn key.
            if (phieu is null || phieu.TrangThai != TrangThaiPhieuDat.CHO_XAC_NHAN || phieu.PhieuNhanPhong is not null || phieu.NgayNhanCoc is not null)
            {
                await redis.ReleaseHoldAsync(ma);
                continue;
            }

            // Khách đang có mã QR chuyển khoản còn hạn → dời hạn đến hết hạn QR thay vì hủy ngay (tránh hủy ngay lúc họ đang chuyển tiền).
            var hanQr = await context.GiaoDichChuyenKhoans
                .Where(x => x.LoaiThamChieu == LoaiThamChieuThanhToan.DAT_COC && x.MaThamChieu == ma
                            && x.TrangThai == TrangThaiGiaoDichChuyenKhoan.CHO_THANH_TOAN && x.HanThanhToan > bayGio.DateTime)
                .MaxAsync(x => (DateTime?)x.HanThanhToan, ct);
            if (hanQr is not null)
            {
                await redis.ScheduleHoldExpiryAsync(ma, new DateTimeOffset(hanQr.Value).AddSeconds(5));
                continue;
            }

            var lyDo = $"Tự động hủy: hết hạn giữ phòng {holdMinutes} phút mà chưa đặt cọc";
            daHuy += await PhieuChoQuaHanService.HuyTuDongAsync(context, [phieu], lyDo, "TU_HUY_PHIEU_HET_HAN_GIU_PHONG",
                $"ngayDonDuKien={{0:yyyy-MM-dd}}; trangThai=CHO_XAC_NHAN->DA_HUY; lyDo={lyDo}", ct);
            if (tx is not null) await tx.CommitAsync(ct);
            await redis.ReleaseHoldAsync(ma); // ZREM + DEL (interceptor cũng gỡ, thao tác idempotent)
        }
        return daHuy;
    }
}
