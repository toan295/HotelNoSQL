using System.Data.Common;
using HotelNoSQL.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HotelNoSQL.Api.NoSql.Cassandra;

/// <summary>
/// Thu NhatKyThaoTac / LichSuTinhTrangPhong vừa được thêm lúc SaveChanges và đẩy vào hàng đợi Cassandra SAU KHI COMMIT.
/// PHẢI đăng ký SAU AuditSaveChangesInterceptor (Program.cs): interceptor kia mới là nơi tạo các bản ghi này trong SavingChanges,
/// EF gọi interceptor theo thứ tự đăng ký nên ở đây mới thấy được chúng.
/// Chỉ Enqueue (không chờ I/O, không ném lỗi) → lỗi Cassandra không bao giờ làm hỏng nghiệp vụ.
/// </summary>
public class LogSyncInterceptor : SaveChangesInterceptor, IDbTransactionInterceptor
{
    private sealed class KeHoach
    {
        public List<NhatKyThaoTac> NhatKy = new();
        public List<LichSuTinhTrangPhong> LichSu = new();
        public bool Rong => NhatKy.Count == 0 && LichSu.Count == 0;
    }

    private readonly IHotelLog _log;
    private KeHoach _dangGhi = new();
    private KeHoach _choCommit = new();

    public LogSyncInterceptor(IHotelLog log) => _log = log;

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

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        SauLuu(eventData.Context);
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        SauLuu(eventData.Context);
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
        var kh = new KeHoach();
        foreach (var e in context.ChangeTracker.Entries())
        {
            if (e.State != EntityState.Added) continue;
            if (e.Entity is NhatKyThaoTac nk) kh.NhatKy.Add(nk);
            else if (e.Entity is LichSuTinhTrangPhong ls) kh.LichSu.Add(ls);
        }
        _dangGhi = kh;
    }

    private void SauLuu(DbContext? context)
    {
        var kh = _dangGhi;
        _dangGhi = new();
        if (kh.Rong) return;
        _choCommit.NhatKy.AddRange(kh.NhatKy);
        _choCommit.LichSu.AddRange(kh.LichSu);
        if (context?.Database.CurrentTransaction is not null) return; // đợi COMMIT
        Day();
    }

    // Lúc này các khóa identity (MaNhatKy) đã có, dùng để dựng event_id xác định.
    private void Day()
    {
        var kh = _choCommit;
        _choCommit = new();
        foreach (var nk in kh.NhatKy) _log.EnqueueAudit(LogMapper.FromNhatKy(nk));
        foreach (var ls in kh.LichSu) _log.EnqueueRoomStatus(LogMapper.FromLichSu(ls));
    }

    public Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        Day();
        return Task.CompletedTask;
    }

    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) => Day();

    public Task TransactionRolledBackAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        _choCommit = new();
        return Task.CompletedTask;
    }

    public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) => _choCommit = new();
}
