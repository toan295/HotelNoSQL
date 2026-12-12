using HotelNoSQL.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.NoSql.Search;

/// <summary>Cờ "bảng SearchOutbox đã có". Program.cs đặt false nếu DB chưa chạy Database/05_NoSql_SearchOutbox.sql để interceptor không làm hỏng nghiệp vụ.</summary>
public class SearchOutboxState
{
    public volatile bool Available = true;
}

/// <summary>
/// Mẫu OUTBOX: thêm dòng SearchOutbox vào CÙNG SaveChanges (cùng giao dịch) với thay đổi Khach/LoaiPhong → tính nguyên tử với dữ liệu nghiệp vụ.
/// Added/Modified → UPSERT, Deleted → DELETE. Chỉ gộp trùng TRONG MỘT lần SaveChanges. KHÔNG gộp với dòng chưa xử lý của lần trước: worker có thể đã nạp bản cũ rồi mới đánh dấu xong, gộp sẽ làm mất thay đổi mới.
/// Không bắt chính SearchOutbox (worker chỉ cập nhật bảng này) nên không tạo vòng lặp.
/// </summary>
public class SearchOutboxInterceptor : SaveChangesInterceptor
{
    private readonly bool _enabled;
    private readonly SearchOutboxState _state;

    public SearchOutboxInterceptor(IOptions<ElasticOptions> options, SearchOutboxState state)
    {
        _enabled = options.Value.Enabled;
        _state = state;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Them(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Them(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Them(DbContext? context)
    {
        if (context is null || !_enabled || !_state.Available) return;

        // (loại, id) → thao tác; Deleted thắng Upsert.
        var can = new Dictionary<(string Type, string Id), string>();
        foreach (var e in context.ChangeTracker.Entries())
        {
            if (e.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            (string Type, string Id)? khoa = e.Entity switch
            {
                Khach k when !string.IsNullOrEmpty(k.MaKhach) => (SearchOutbox.Guest, k.MaKhach),
                LoaiPhong lp when !string.IsNullOrEmpty(lp.MaLoai) => (SearchOutbox.RoomType, lp.MaLoai),
                _ => null
            };
            if (khoa is null) continue;
            var op = e.State == EntityState.Deleted ? SearchOutbox.Delete : SearchOutbox.Upsert;
            if (!can.TryGetValue(khoa.Value, out var cu) || op == SearchOutbox.Delete) can[khoa.Value] = op;
            else if (cu == SearchOutbox.Delete) { /* giữ DELETE */ }
        }
        if (can.Count == 0) return;

        var bayGio = DateTime.Now;
        foreach (var ((type, id), op) in can)
        {
            context.Set<SearchOutbox>().Add(new SearchOutbox { EntityType = type, EntityId = id, Operation = op, CreatedAt = bayGio });
        }
    }
}
