using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.NoSql;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.Tests.Component;

// Test tổng quan Redis cho màn hình giám sát bằng IHotelRedis giả (không cần Docker).
public class RedisAdminTests
{
    private sealed class FakeAdminRedis : IHotelRedis
    {
        public bool Up = true;
        public List<RedisHoldInfo> Holds = new();
        public List<RedisLoginLockInfo> Locks = new();
        public int AvailKeys;
        public List<string> DaMoKhoa = new();

        public Task<bool> IsUpAsync() => Task.FromResult(Up);
        public Task<IReadOnlyList<RedisHoldInfo>> ListHoldsAsync(int max = 100) => Task.FromResult<IReadOnlyList<RedisHoldInfo>>(Up ? Holds : []);
        public Task<IReadOnlyList<RedisLoginLockInfo>> ListLoginLocksAsync(int max = 100) => Task.FromResult<IReadOnlyList<RedisLoginLockInfo>>(Up ? Locks : []);
        public Task<int> CountAvailabilityKeysAsync() => Task.FromResult(AvailKeys);
        public Task<bool> UnlockLoginAsync(string user) { DaMoKhoa.Add(user); return Task.FromResult(Locks.RemoveAll(x => x.User == user) > 0); }

        public Task<(long Count, TimeSpan? Ttl)> GetLoginFailAsync(string user) => throw new NotImplementedException();
        public Task<long> IncrementLoginFailAsync(string user, TimeSpan ttl) => throw new NotImplementedException();
        public Task ResetLoginFailAsync(string user) => throw new NotImplementedException();
        public Task<string?> GetCacheAsync(string key) => throw new NotImplementedException();
        public Task SetCacheAsync(string key, string value, TimeSpan ttl) => throw new NotImplementedException();
        public Task InvalidateAvailabilityAsync() => throw new NotImplementedException();
        public Task PlaceHoldAsync(string maPhieuDat, string maKhach, DateTime createdAt, DateTimeOffset expiresAt) => throw new NotImplementedException();
        public Task ReleaseHoldAsync(string maPhieuDat) => throw new NotImplementedException();
        public Task ScheduleHoldExpiryAsync(string maPhieuDat, DateTimeOffset at) => throw new NotImplementedException();
        public Task<TimeSpan?> GetHoldTtlAsync(string maPhieuDat) => throw new NotImplementedException();
        public Task<IReadOnlyList<string>> GetExpiredHoldsAsync(DateTimeOffset now) => throw new NotImplementedException();
        public Task RemoveHoldExpiryAsync(string maPhieuDat) => throw new NotImplementedException();
    }

    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 11, 21, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static RedisOverviewService Tao(FakeAdminRedis redis, bool enabled = true, FakeClock? clock = null)
        => new(redis, Options.Create(new RedisOptions { Enabled = enabled, LoginMaxFails = 5 }), clock ?? new FakeClock());

    [Fact]
    public async Task Overview_AnhXaHoldVaLock_DungNguong()
    {
        var clock = new FakeClock();
        var redis = new FakeAdminRedis
        {
            AvailKeys = 3,
            Holds =
            {
                new("BK1", "KH01", clock.Now.AddMinutes(10), 600),
                new("BK2", null, clock.Now.AddMinutes(-1), null) // key hold đã hết hạn nhưng còn trong ZSET
            },
            Locks =
            {
                new("an", 2, 800),
                new("binh", 5, 600),
                new("chi", 7, 120)
            }
        };

        var kq = await Tao(redis, clock: clock).GetOverviewAsync();

        Assert.True(kq.Up);
        Assert.Equal(3, kq.AvailabilityKeys);
        Assert.Equal(("BK1", "KH01", 600L), (kq.Holds[0].MaPhieuDat, kq.Holds[0].MaKhach, kq.Holds[0].SecondsLeft));
        Assert.Equal(0, kq.Holds[1].SecondsLeft); // quá hạn → 0 (không âm)
        // locked đúng ngưỡng: 2 lần chưa khóa; 5 và 7 lần là khóa; sắp xếp khóa trước, nhiều lần sai trước
        Assert.Equal(["chi", "binh", "an"], kq.LoginLocks.Select(x => x.User));
        Assert.Equal([true, true, false], kq.LoginLocks.Select(x => x.Locked));
    }

    [Fact]
    public async Task Overview_NguongChinhXac_4LanChuaKhoa_5LanKhoa()
    {
        var redis = new FakeAdminRedis { Locks = { new("u4", 4, 10), new("u5", 5, 10) } };
        var kq = await Tao(redis).GetOverviewAsync();
        Assert.False(kq.LoginLocks.Single(x => x.User == "u4").Locked);
        Assert.True(kq.LoginLocks.Single(x => x.User == "u5").Locked);
    }

    [Fact]
    public async Task Overview_RedisTatHoacTatCauHinh_UpFalse_DanhSachRong()
    {
        var tat = await Tao(new FakeAdminRedis { Up = false, Holds = { new("BK1", null, DateTimeOffset.Now, 1) } }).GetOverviewAsync();
        Assert.False(tat.Up);
        Assert.Empty(tat.Holds);
        Assert.Empty(tat.LoginLocks);

        var khongCauHinh = await Tao(new FakeAdminRedis(), enabled: false).GetOverviewAsync();
        Assert.False(khongCauHinh.Up);
    }

    [Fact]
    public async Task NullHotelRedis_Overview_KhongNemLoi()
    {
        var svc = new RedisOverviewService(NullHotelRedis.Instance, Options.Create(new RedisOptions()));
        var kq = await svc.GetOverviewAsync();
        Assert.False(kq.Up);
        Assert.False(await svc.UnlockAsync("x"));
    }

    [Fact]
    public async Task Unlock_GoiDungKhoa_VaChuanHoaTen()
    {
        var redis = new FakeAdminRedis { Locks = { new("letan2", 5, 100) } };
        var svc = Tao(redis);

        Assert.True(await svc.UnlockAsync("  letan2 "));
        Assert.Equal(["letan2"], redis.DaMoKhoa);
        Assert.Empty(redis.Locks);
        Assert.False(await svc.UnlockAsync("letan2")); // đã mở rồi
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Unlock_TenRong_400(string ten)
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Tao(new FakeAdminRedis()).UnlockAsync(ten));
        Assert.Equal(400, ex.StatusCode);
    }
}
