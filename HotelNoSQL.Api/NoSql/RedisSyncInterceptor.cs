using System.Data.Common;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.NoSql;

/// <summary>
/// Điểm tập trung đồng bộ Redis sau khi SQL ghi thành công (và đã COMMIT nếu đang trong transaction):
///  - InvalidateAvailability(): xóa cache tồn phòng khi đổi phiếu đặt/nhận/đổi phòng/phòng/loại phòng.
///  - Giữ phòng: phiếu mới CHO_XAC_NHAN → đặt hold; phiếu rời CHO_XAC_NHAN (cọc/hủy/không đến...) → gỡ hold.
/// Làm ở tầng SaveChanges để không phải rải lệnh Redis vào ~15 hàm nghiệp vụ (kể cả webhook ngân hàng, tự hủy).
/// Redis lỗi chỉ bị bỏ qua (IHotelRedis không ném lỗi) nên không ảnh hưởng luồng SQL.
/// </summary>
public class RedisSyncInterceptor : SaveChangesInterceptor, IDbTransactionInterceptor
{
    // Các entity làm thay đổi tồn phòng / giá hiển thị.
    private static readonly HashSet<Type> KieuLamDoiTonPhong =
    [
        typeof(PhieuDatPhong), typeof(ChiTietPhieuDat), typeof(PhieuNhanPhong), typeof(ChiTietPhieuNhan),
        typeof(PhieuDoiPhong), typeof(Phong), typeof(LoaiPhong), typeof(LichSuTinhTrangPhong)
    ];

    private sealed class KeHoach
    {
        public bool XoaCacheTonPhong;
        public Dictionary<string, (string MaKhach, DateTime NgayDat)> DatHold = new();
        public HashSet<string> GoHold = new();
        public bool Rong => !XoaCacheTonPhong && DatHold.Count == 0 && GoHold.Count == 0;
    }

    private readonly IHotelRedis _redis;
    private readonly RedisOptions _options;
    private KeHoach _dangGhi = new();   // thu thập trước SaveChanges (khi trạng thái entity còn nguyên)
    private KeHoach _choCommit = new(); // đã SaveChanges xong, chờ COMMIT nếu đang trong transaction

    public RedisSyncInterceptor(IHotelRedis redis, IOptions<RedisOptions> options)
    {
        _redis = redis;
        _options = options.Value;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Thu(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Thu(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await SauLuuAsync(eventData.Context);
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        SauLuuAsync(eventData.Context).GetAwaiter().GetResult();
        return base.SavedChanges(eventData, result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _dangGhi = new();
    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _dangGhi = new();
        return Task.CompletedTask;
    }

    private void Thu(DbContext? context)
    {
        if (context is null) return;
        var kh = _dangGhi;
        foreach (var e in context.ChangeTracker.Entries())
        {
            if (e.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            if (KieuLamDoiTonPhong.Contains(e.Entity.GetType())) kh.XoaCacheTonPhong = true;

            if (e.Entity is not PhieuDatPhong p) continue;
            if (e.State == EntityState.Added)
            {
                if (p.TrangThai == TrangThaiPhieuDat.CHO_XAC_NHAN) kh.DatHold[p.MaPhieuDat] = (p.MaKhach, p.NgayDat);
            }
            else if (e.State == EntityState.Deleted)
            {
                kh.GoHold.Add(p.MaPhieuDat);
            }
            else if (e.Property(nameof(PhieuDatPhong.TrangThai)) is { IsModified: true } tt && !Equals(tt.OriginalValue, p.TrangThai))
            {
                if (p.TrangThai == TrangThaiPhieuDat.CHO_XAC_NHAN) kh.DatHold[p.MaPhieuDat] = (p.MaKhach, p.NgayDat);
                else { kh.GoHold.Add(p.MaPhieuDat); kh.DatHold.Remove(p.MaPhieuDat); }
            }
        }
    }

    private async Task SauLuuAsync(DbContext? context)
    {
        var kh = _dangGhi;
        _dangGhi = new();
        if (kh.Rong) return;

        // Gộp vào kế hoạch chờ commit.
        _choCommit.XoaCacheTonPhong |= kh.XoaCacheTonPhong;
        foreach (var (ma, v) in kh.DatHold) { _choCommit.DatHold[ma] = v; _choCommit.GoHold.Remove(ma); }
        foreach (var ma in kh.GoHold) { _choCommit.GoHold.Add(ma); _choCommit.DatHold.Remove(ma); }

        // Đang trong transaction của người dùng → đợi COMMIT (tránh nạp lại cache cũ trước khi commit).
        if (context?.Database.CurrentTransaction is not null) return;
        await ChayAsync();
    }

    private async Task ChayAsync()
    {
        var kh = _choCommit;
        _choCommit = new();
        if (kh.Rong) return;

        if (kh.XoaCacheTonPhong) await _redis.InvalidateAvailabilityAsync();
        foreach (var ma in kh.GoHold) await _redis.ReleaseHoldAsync(ma);
        if (_options.HoldEnabled)
            foreach (var (ma, v) in kh.DatHold)
                await _redis.PlaceHoldAsync(ma, v.MaKhach, v.NgayDat, DateTimeOffset.Now.AddMinutes(Math.Max(1, _options.HoldMinutes)));
    }

    public Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        => ChayAsync();

    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData)
        => ChayAsync().GetAwaiter().GetResult();

    public Task TransactionRolledBackAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        _choCommit = new();
        return Task.CompletedTask;
    }

    public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) => _choCommit = new();
}
