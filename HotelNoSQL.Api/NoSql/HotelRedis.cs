using System.Text.Json;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace HotelNoSQL.Api.NoSql;

/// <summary>
/// Lớp bao Redis cho nghiệp vụ khách sạn. QUY ƯỚC: mọi hàm đều "an toàn" — không bao giờ ném lỗi,
/// Redis tắt/lỗi thì trả giá trị mặc định (0 / null / rỗng) và ghi log Warning.
/// </summary>
public interface IHotelRedis
{
    // --- Khóa đăng nhập: login:fail:{user} ---
    Task<(long Count, TimeSpan? Ttl)> GetLoginFailAsync(string user);
    Task<long> IncrementLoginFailAsync(string user, TimeSpan ttl);
    Task ResetLoginFailAsync(string user);

    // --- Cache tồn phòng: avail:* ---
    Task<string?> GetCacheAsync(string key);
    Task SetCacheAsync(string key, string value, TimeSpan ttl);
    Task InvalidateAvailabilityAsync();

    // --- Giữ phòng: hold:{ma} + ZSET holds:expiry ---
    Task PlaceHoldAsync(string maPhieuDat, string maKhach, DateTime createdAt, DateTimeOffset expiresAt);
    Task ReleaseHoldAsync(string maPhieuDat);
    Task ScheduleHoldExpiryAsync(string maPhieuDat, DateTimeOffset at);
    Task<TimeSpan?> GetHoldTtlAsync(string maPhieuDat);
    Task<IReadOnlyList<string>> GetExpiredHoldsAsync(DateTimeOffset now);
    Task RemoveHoldExpiryAsync(string maPhieuDat);

    // --- Giám sát (màn hình quản trị): đọc tổng quan, an toàn như các hàm khác ---
    Task<bool> IsUpAsync();
    Task<IReadOnlyList<RedisHoldInfo>> ListHoldsAsync(int max = 100);
    Task<IReadOnlyList<RedisLoginLockInfo>> ListLoginLocksAsync(int max = 100);
    Task<int> CountAvailabilityKeysAsync();
    Task<bool> UnlockLoginAsync(string user);
}

/// <summary>Một phiếu đang giữ phòng: member của ZSET holds:expiry (score = hạn, unix giây) + dữ liệu từ hold:{ma} nếu còn.</summary>
public record RedisHoldInfo(string MaPhieuDat, string? MaKhach, DateTimeOffset ExpiresAt, long? TtlSeconds);

/// <summary>Bộ đếm đăng nhập sai login:fail:{user}.</summary>
public record RedisLoginLockInfo(string User, long Fails, long? TtlSeconds);

/// <summary>Bản "không làm gì" — dùng khi chưa cấu hình Redis (ví dụ test cũ tạo service thủ công).</summary>
public sealed class NullHotelRedis : IHotelRedis
{
    public static readonly NullHotelRedis Instance = new();
    public Task<(long Count, TimeSpan? Ttl)> GetLoginFailAsync(string user) => Task.FromResult((0L, (TimeSpan?)null));
    public Task<long> IncrementLoginFailAsync(string user, TimeSpan ttl) => Task.FromResult(0L);
    public Task ResetLoginFailAsync(string user) => Task.CompletedTask;
    public Task<string?> GetCacheAsync(string key) => Task.FromResult<string?>(null);
    public Task SetCacheAsync(string key, string value, TimeSpan ttl) => Task.CompletedTask;
    public Task InvalidateAvailabilityAsync() => Task.CompletedTask;
    public Task PlaceHoldAsync(string maPhieuDat, string maKhach, DateTime createdAt, DateTimeOffset expiresAt) => Task.CompletedTask;
    public Task ReleaseHoldAsync(string maPhieuDat) => Task.CompletedTask;
    public Task ScheduleHoldExpiryAsync(string maPhieuDat, DateTimeOffset at) => Task.CompletedTask;
    public Task<TimeSpan?> GetHoldTtlAsync(string maPhieuDat) => Task.FromResult<TimeSpan?>(null);
    public Task<IReadOnlyList<string>> GetExpiredHoldsAsync(DateTimeOffset now) => Task.FromResult<IReadOnlyList<string>>([]);
    public Task RemoveHoldExpiryAsync(string maPhieuDat) => Task.CompletedTask;
    public Task<bool> IsUpAsync() => Task.FromResult(false);
    public Task<IReadOnlyList<RedisHoldInfo>> ListHoldsAsync(int max = 100) => Task.FromResult<IReadOnlyList<RedisHoldInfo>>([]);
    public Task<IReadOnlyList<RedisLoginLockInfo>> ListLoginLocksAsync(int max = 100) => Task.FromResult<IReadOnlyList<RedisLoginLockInfo>>([]);
    public Task<int> CountAvailabilityKeysAsync() => Task.FromResult(0);
    public Task<bool> UnlockLoginAsync(string user) => Task.FromResult(false);
}

public class HotelRedis : IHotelRedis
{
    public const string LoginFailPrefix = "login:fail:";
    public const string AvailabilityPrefix = "avail:";
    public const string HoldPrefix = "hold:";
    public const string HoldExpiryKey = "holds:expiry";

    // Mạch ngắt: sau 1 lỗi, bỏ qua Redis trong khoảng này để request không phải chờ timeout lặp lại.
    private static readonly TimeSpan CooldownSauLoi = TimeSpan.FromSeconds(10);

    private readonly IServiceProvider _sp;
    private readonly RedisOptions _options;
    private readonly ILogger<HotelRedis> _logger;
    private long _tamNgungDenTicks;

    public HotelRedis(IServiceProvider sp, IOptions<RedisOptions> options, ILogger<HotelRedis> logger)
    {
        _sp = sp;
        _options = options.Value;
        _logger = logger;
    }

    private async Task<T> ChayAsync<T>(string tenLenh, Func<IDatabase, Task<T>> viec, T macDinh)
    {
        if (!_options.Enabled) return macDinh;
        if (Environment.TickCount64 < Interlocked.Read(ref _tamNgungDenTicks)) return macDinh;
        try
        {
            // Resolve + Connect có thể chặn đồng bộ → đẩy sang thread khác và giới hạn 2 giây.
            var task = Task.Run(async () => await viec(_sp.GetRequiredService<IConnectionMultiplexer>().GetDatabase()));
            if (await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(2))) != task)
            {
                _ = task.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                throw new TimeoutException("Redis không phản hồi trong 2 giây");
            }
            return await task;
        }
        catch (Exception ex)
        {
            Interlocked.Exchange(ref _tamNgungDenTicks, Environment.TickCount64 + (long)CooldownSauLoi.TotalMilliseconds);
            _logger.LogWarning("Redis lỗi ở lệnh {Lenh} ({Loi}); bỏ qua Redis {Giay}s.", tenLenh, ex.Message, (int)CooldownSauLoi.TotalSeconds);
            return macDinh;
        }
    }

    private static string KeyDangNhap(string user) => LoginFailPrefix + user.Trim().ToLowerInvariant();

    public async Task<(long Count, TimeSpan? Ttl)> GetLoginFailAsync(string user)
        => await ChayAsync("GET login:fail", async db =>
        {
            var v = await db.StringGetWithExpiryAsync(KeyDangNhap(user));
            return (v.Value.HasValue && long.TryParse((string?)v.Value, out var n) ? n : 0L, v.Expiry);
        }, (0L, (TimeSpan?)null));

    public Task<long> IncrementLoginFailAsync(string user, TimeSpan ttl)
        => ChayAsync("INCR login:fail", async db =>
        {
            var key = KeyDangNhap(user);
            var n = await db.StringIncrementAsync(key);
            if (n == 1) await db.KeyExpireAsync(key, ttl); // đặt TTL ở lần sai đầu tiên
            return n;
        }, 0L);

    public Task ResetLoginFailAsync(string user)
        => ChayAsync("DEL login:fail", db => db.KeyDeleteAsync(KeyDangNhap(user)), false);

    public Task<string?> GetCacheAsync(string key)
        => ChayAsync("GET cache", async db => (string?)await db.StringGetAsync(key), null);

    public Task SetCacheAsync(string key, string value, TimeSpan ttl)
        => ChayAsync("SET cache", db => db.StringSetAsync(key, value, ttl), false);

    // Xóa theo pattern bằng SCAN (IServer.KeysAsync), KHÔNG dùng lệnh KEYS.
    public Task InvalidateAvailabilityAsync()
        => ChayAsync("SCAN+DEL avail:*", async db =>
        {
            var mux = db.Multiplexer;
            foreach (var ep in mux.GetEndPoints())
            {
                var server = mux.GetServer(ep);
                if (server.IsReplica || !server.IsConnected) continue;
                var keys = new List<RedisKey>();
                await foreach (var k in server.KeysAsync(pattern: AvailabilityPrefix + "*", pageSize: 250)) keys.Add(k);
                if (keys.Count > 0) await db.KeyDeleteAsync(keys.ToArray());
            }
            return true;
        }, false);

    public Task PlaceHoldAsync(string maPhieuDat, string maKhach, DateTime createdAt, DateTimeOffset expiresAt)
        => ChayAsync("SET hold + ZADD", async db =>
        {
            var ttl = expiresAt - DateTimeOffset.Now;
            if (ttl <= TimeSpan.Zero) ttl = TimeSpan.FromSeconds(1);
            var json = JsonSerializer.Serialize(new { maKhach, createdAt, expiresAt });
            await db.StringSetAsync(HoldPrefix + maPhieuDat, json, ttl);
            await db.SortedSetAddAsync(HoldExpiryKey, maPhieuDat, expiresAt.ToUnixTimeSeconds());
            return true;
        }, false);

    public Task ReleaseHoldAsync(string maPhieuDat)
        => ChayAsync("DEL hold + ZREM", async db =>
        {
            await db.KeyDeleteAsync(HoldPrefix + maPhieuDat);
            await db.SortedSetRemoveAsync(HoldExpiryKey, maPhieuDat);
            return true;
        }, false);

    public Task ScheduleHoldExpiryAsync(string maPhieuDat, DateTimeOffset at)
        => ChayAsync("ZADD holds:expiry", db => db.SortedSetAddAsync(HoldExpiryKey, maPhieuDat, at.ToUnixTimeSeconds()), false);

    public Task<TimeSpan?> GetHoldTtlAsync(string maPhieuDat)
        => ChayAsync("TTL hold", db => db.KeyTimeToLiveAsync(HoldPrefix + maPhieuDat), null);

    public Task<IReadOnlyList<string>> GetExpiredHoldsAsync(DateTimeOffset now)
        => ChayAsync<IReadOnlyList<string>>("ZRANGEBYSCORE holds:expiry", async db =>
            (await db.SortedSetRangeByScoreAsync(HoldExpiryKey, double.NegativeInfinity, now.ToUnixTimeSeconds(), take: 200))
                .Select(x => (string)x!).ToList(), []);

    public Task RemoveHoldExpiryAsync(string maPhieuDat)
        => ChayAsync("ZREM holds:expiry", db => db.SortedSetRemoveAsync(HoldExpiryKey, maPhieuDat), false);

    public Task<bool> IsUpAsync()
        => ChayAsync("PING", async db => { await db.PingAsync(); return true; }, false);

    // ZSET holds:expiry theo thứ tự hết hạn sớm → muộn (tối đa max) + TTL/JSON của hold:{ma}.
    public Task<IReadOnlyList<RedisHoldInfo>> ListHoldsAsync(int max = 100)
        => ChayAsync<IReadOnlyList<RedisHoldInfo>>("ZRANGE holds:expiry", async db =>
        {
            var gioiHan = Math.Clamp(max, 1, 100);
            var dong = await db.SortedSetRangeByRankWithScoresAsync(HoldExpiryKey, 0, gioiHan - 1);
            var kq = new List<RedisHoldInfo>();
            foreach (var d in dong)
            {
                var ma = (string)d.Element!;
                var ttl = await db.KeyTimeToLiveAsync(HoldPrefix + ma);
                string? maKhach = null;
                var json = await db.StringGetAsync(HoldPrefix + ma);
                if (json.HasValue)
                {
                    try { maKhach = JsonDocument.Parse((string)json!).RootElement.TryGetProperty("maKhach", out var k) ? k.GetString() : null; }
                    catch (JsonException) { }
                }
                kq.Add(new RedisHoldInfo(ma, maKhach, DateTimeOffset.FromUnixTimeSeconds((long)d.Score), ttl is { } t ? (long)Math.Ceiling(t.TotalSeconds) : null));
            }
            return kq;
        }, []);

    // SCAN login:fail:* (không dùng KEYS).
    public Task<IReadOnlyList<RedisLoginLockInfo>> ListLoginLocksAsync(int max = 100)
        => ChayAsync<IReadOnlyList<RedisLoginLockInfo>>("SCAN login:fail:*", async db =>
        {
            var gioiHan = Math.Clamp(max, 1, 100);
            var kq = new List<RedisLoginLockInfo>();
            foreach (var ep in db.Multiplexer.GetEndPoints())
            {
                var server = db.Multiplexer.GetServer(ep);
                if (server.IsReplica || !server.IsConnected) continue;
                await foreach (var key in server.KeysAsync(pattern: LoginFailPrefix + "*", pageSize: 100))
                {
                    var v = await db.StringGetWithExpiryAsync(key);
                    if (!v.Value.HasValue || !long.TryParse((string?)v.Value, out var n)) continue;
                    kq.Add(new RedisLoginLockInfo(((string)key!)[LoginFailPrefix.Length..], n, v.Expiry is { } e ? (long)Math.Ceiling(e.TotalSeconds) : null));
                    if (kq.Count >= gioiHan) return kq;
                }
            }
            return kq;
        }, []);

    public Task<int> CountAvailabilityKeysAsync()
        => ChayAsync("SCAN avail:*", async db =>
        {
            var dem = 0;
            foreach (var ep in db.Multiplexer.GetEndPoints())
            {
                var server = db.Multiplexer.GetServer(ep);
                if (server.IsReplica || !server.IsConnected) continue;
                await foreach (var _ in server.KeysAsync(pattern: AvailabilityPrefix + "*", pageSize: 250)) dem++;
            }
            return dem;
        }, 0);

    public Task<bool> UnlockLoginAsync(string user)
        => ChayAsync("DEL login:fail", db => db.KeyDeleteAsync(KeyDangNhap(user)), false);
}

/// <summary>Scoped: RoomTypeService ghi kết quả HIT/MISS để controller gắn header X-Cache.</summary>
public class AvailabilityCacheInfo
{
    public bool Hit { get; set; }
}
