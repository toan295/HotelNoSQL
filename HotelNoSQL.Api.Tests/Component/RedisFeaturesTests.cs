using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.NoSql;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.Tests.Component;

// Test 3 chức năng Redis bằng IHotelRedis giả (in-memory) — không cần Docker.
public class RedisFeaturesTests
{
    private sealed class FakeHotelRedis : IHotelRedis
    {
        public Dictionary<string, long> Fails = new();
        public Dictionary<string, string> Cache = new();
        public Dictionary<string, DateTimeOffset> Holds = new();   // hold:{ma} → hết hạn
        public Dictionary<string, DateTimeOffset> Expiry = new();  // ZSET holds:expiry
        public int InvalidateCount;
        public int CacheGets;

        public Task<(long Count, TimeSpan? Ttl)> GetLoginFailAsync(string user)
            => Task.FromResult((Fails.GetValueOrDefault(user.ToLowerInvariant()), (TimeSpan?)TimeSpan.FromMinutes(15)));
        public Task<long> IncrementLoginFailAsync(string user, TimeSpan ttl)
        {
            var k = user.ToLowerInvariant();
            Fails[k] = Fails.GetValueOrDefault(k) + 1;
            return Task.FromResult(Fails[k]);
        }
        public Task ResetLoginFailAsync(string user) { Fails.Remove(user.ToLowerInvariant()); return Task.CompletedTask; }
        public Task<string?> GetCacheAsync(string key) { CacheGets++; return Task.FromResult(Cache.GetValueOrDefault(key)); }
        public Task SetCacheAsync(string key, string value, TimeSpan ttl) { Cache[key] = value; return Task.CompletedTask; }
        public Task InvalidateAvailabilityAsync() { InvalidateCount++; Cache.Clear(); return Task.CompletedTask; }
        public Task PlaceHoldAsync(string ma, string maKhach, DateTime createdAt, DateTimeOffset expiresAt)
        {
            Holds[ma] = expiresAt; Expiry[ma] = expiresAt; return Task.CompletedTask;
        }
        public Task ReleaseHoldAsync(string ma) { Holds.Remove(ma); Expiry.Remove(ma); return Task.CompletedTask; }
        public Task ScheduleHoldExpiryAsync(string ma, DateTimeOffset at) { Expiry[ma] = at; return Task.CompletedTask; }
        public Task<TimeSpan?> GetHoldTtlAsync(string ma)
            => Task.FromResult(Holds.TryGetValue(ma, out var t) ? (TimeSpan?)(t - DateTimeOffset.Now) : null);
        public Task<IReadOnlyList<string>> GetExpiredHoldsAsync(DateTimeOffset now)
            => Task.FromResult<IReadOnlyList<string>>(Expiry.Where(x => x.Value <= now).Select(x => x.Key).ToList());
        public Task RemoveHoldExpiryAsync(string ma) { Expiry.Remove(ma); return Task.CompletedTask; }
        public Task<bool> IsUpAsync() => Task.FromResult(true);
        public Task<IReadOnlyList<RedisHoldInfo>> ListHoldsAsync(int max = 100) => Task.FromResult<IReadOnlyList<RedisHoldInfo>>([]);
        public Task<IReadOnlyList<RedisLoginLockInfo>> ListLoginLocksAsync(int max = 100) => Task.FromResult<IReadOnlyList<RedisLoginLockInfo>>([]);
        public Task<int> CountAvailabilityKeysAsync() => Task.FromResult(0);
        public Task<bool> UnlockLoginAsync(string user) => Task.FromResult(Fails.Remove(user.ToLowerInvariant()));
    }

    private sealed class FakeTokenService : ITokenService
    {
        public string GenerateAccessToken(TaiKhoan taiKhoan, string vaiTro) => "tok";
        public string GenerateRefreshToken() => "ref";
        public int AccessTokenExpiryMinutes => 60;
        public int RefreshTokenExpiryDays => 7;
    }

    private static readonly IOptions<RedisOptions> Opts = Options.Create(new RedisOptions());

    private static HotelNoSQLDbContext TaoContext(string db, params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] interceptors)
        => new(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(db).AddInterceptors(interceptors).Options);

    // ---------- (a) Khóa đăng nhập ----------
    private static async Task<string> SeedTaiKhoanAsync()
    {
        var db = Guid.NewGuid().ToString();
        await using var c = TaoContext(db);
        c.Khachs.Add(new Khach { MaKhach = "KH01", HoTen = "A", SoDT = "0900000009" });
        c.TaiKhoans.Add(new TaiKhoan
        {
            TenDN = "0900000009", MatKhau = BCrypt.Net.BCrypt.HashPassword("Dung12345"),
            LoaiTaiKhoan = LoaiTaiKhoan.KHACH_HANG, MaKhach = "KH01", TrangThai = TrangThaiTaiKhoan.HOAT_DONG
        });
        await c.SaveChangesAsync();
        return db;
    }

    [Fact]
    public async Task DangNhapSai4Lan_LanDungVanDuocVaResetBoDem()
    {
        var db = await SeedTaiKhoanAsync();
        var redis = new FakeHotelRedis();
        await using var c = TaoContext(db);
        var svc = new AuthService(c, new FakeTokenService(), NullLogger<AuthService>.Instance, redis, Opts);

        for (var i = 0; i < 4; i++)
            await Assert.ThrowsAsync<ApiException>(() => svc.LoginAsync(new LoginRequest { TenDangNhap = "0900000009", MatKhau = "sai" }));
        Assert.Equal(4, redis.Fails["0900000009"]);

        var ok = await svc.LoginAsync(new LoginRequest { TenDangNhap = "0900000009", MatKhau = "Dung12345" });
        Assert.NotNull(ok.AccessToken);
        Assert.Empty(redis.Fails);
    }

    [Fact]
    public async Task DangNhapSai5Lan_Lan6BiKhoaTamKeCaMatKhauDung()
    {
        var db = await SeedTaiKhoanAsync();
        var redis = new FakeHotelRedis { Fails = { ["0900000009"] = 5 } }; // đã sai 5 lần
        await using var c = TaoContext(db);
        var svc = new AuthService(c, new FakeTokenService(), NullLogger<AuthService>.Instance, redis, Opts);

        var ex = await Assert.ThrowsAsync<ApiException>(() => svc.LoginAsync(new LoginRequest { TenDangNhap = "0900000009", MatKhau = "Dung12345" }));
        Assert.Equal(429, ex.StatusCode);
        Assert.Contains("15 phút", ex.Message);
    }

    [Fact]
    public async Task TenKhongTonTai_VanDemNhungThongBaoGiuNguyen()
    {
        var db = await SeedTaiKhoanAsync();
        var redis = new FakeHotelRedis();
        await using var c = TaoContext(db);
        var svc = new AuthService(c, new FakeTokenService(), NullLogger<AuthService>.Instance, redis, Opts);

        var ex = await Assert.ThrowsAsync<ApiException>(() => svc.LoginAsync(new LoginRequest { TenDangNhap = "khongco", MatKhau = "x" }));
        Assert.Equal("SAI_TAI_KHOAN_MAT_KHAU", ex.Code);
        Assert.Equal(1, redis.Fails["khongco"]);
    }

    // ---------- (b) Cache tồn phòng ----------
    private static async Task<string> SeedPhongAsync()
    {
        var db = Guid.NewGuid().ToString();
        await using var c = TaoContext(db);
        c.LoaiPhongs.Add(new LoaiPhong { MaLoai = "LP01", TenLoai = "Standard", SoNguoiTieuChuan = 2, DonGia = 500000, PhuThu = 0 });
        c.Phongs.Add(new Phong { MaPhong = "P101", TenPhong = "101", Tang = 1, MaLoai = "LP01", TinhTrang = TinhTrangPhong.VC });
        await c.SaveChangesAsync();
        return db;
    }

    [Fact]
    public async Task TonPhong_LanHaiHit_KhongChamDb_VaBiXoaKhiDoiDuLieu()
    {
        var db = await SeedPhongAsync();
        var redis = new FakeHotelRedis();
        var sync = new RedisSyncInterceptor(redis, Opts);
        await using var c = TaoContext(db, sync);
        var info = new AvailabilityCacheInfo();
        var svc = new RoomTypeService(c, null!, null!, redis, Opts, info);
        var nhan = DateOnly.FromDateTime(DateTime.Now).AddDays(5);
        var tra = nhan.AddDays(2);

        var l1 = await svc.GetAvailabilityAsync(nhan, tra, 2);
        Assert.False(info.Hit);
        Assert.Single(redis.Cache);

        // Xóa dữ liệu trong DB: nếu lần 2 vẫn trả đúng kết quả cũ → chắc chắn lấy từ cache, không truy vấn SQL.
        await using (var c2 = TaoContext(db)) { c2.Phongs.RemoveRange(c2.Phongs); await c2.SaveChangesAsync(); }
        var l2 = await svc.GetAvailabilityAsync(nhan, tra, 2);
        Assert.True(info.Hit);
        Assert.Equal(l1[0].SoPhongTrong, l2[0].SoPhongTrong);

        // Tạo phiếu đặt phòng (qua context có interceptor) → cache bị xóa.
        c.Khachs.Add(new Khach { MaKhach = "KH01", HoTen = "A", SoDT = "0900000001" });
        c.PhieuDatPhongs.Add(new PhieuDatPhong { MaPhieuDat = "BK1", MaKhach = "KH01", NgayDat = DateTime.Now, NgayDonDuKien = nhan, NgayTraDuKien = tra, TrangThai = TrangThaiPhieuDat.CHO_XAC_NHAN });
        await c.SaveChangesAsync();
        Assert.Equal(1, redis.InvalidateCount);
        Assert.Empty(redis.Cache);
        Assert.True(redis.Holds.ContainsKey("BK1")); // phiếu chưa cọc → có hold

        await using var c3 = TaoContext(db); // context mới (c còn giữ phòng cũ trong tracker)
        var info3 = new AvailabilityCacheInfo();
        var l3 = await new RoomTypeService(c3, null!, null!, redis, Opts, info3).GetAvailabilityAsync(nhan, tra, 2);
        Assert.False(info3.Hit);
        Assert.Equal(0, l3[0].SoPhongTrong); // phòng đã bị xóa → tính lại từ DB
    }

    // ---------- (c) HoldExpiryService ----------
    private static async Task<string> SeedPhieuAsync(TrangThaiPhieuDat tt, DateTime? ngayNhanCoc = null)
    {
        var db = Guid.NewGuid().ToString();
        await using var c = TaoContext(db);
        c.Khachs.Add(new Khach { MaKhach = "KH01", HoTen = "A", SoDT = "0900000001" });
        c.PhieuDatPhongs.Add(new PhieuDatPhong
        {
            MaPhieuDat = "BK1", MaKhach = "KH01", NgayDat = DateTime.Now.AddHours(-1),
            NgayDonDuKien = DateOnly.FromDateTime(DateTime.Now).AddDays(10), NgayTraDuKien = DateOnly.FromDateTime(DateTime.Now).AddDays(12),
            TrangThai = tt, NgayNhanCoc = ngayNhanCoc
        });
        await c.SaveChangesAsync();
        return db;
    }

    [Fact]
    public async Task HoldHetHan_HuyPhieuChoXacNhan()
    {
        var db = await SeedPhieuAsync(TrangThaiPhieuDat.CHO_XAC_NHAN);
        var redis = new FakeHotelRedis { Expiry = { ["BK1"] = DateTimeOffset.Now.AddMinutes(-1) }, Holds = { ["BK1"] = DateTimeOffset.Now.AddMinutes(-1) } };
        await using var c = TaoContext(db, new RedisSyncInterceptor(redis, Opts));

        var so = await HoldExpiryService.DonAsync(c, redis, DateTimeOffset.Now, 30);

        Assert.Equal(1, so);
        await using var kt = TaoContext(db);
        var p = await kt.PhieuDatPhongs.AsNoTracking().FirstAsync();
        Assert.Equal(TrangThaiPhieuDat.DA_HUY, p.TrangThai);
        Assert.Equal(PhieuChoQuaHanService.HuyBoiHeThong, p.HuyBoi);
        Assert.Contains("hết hạn giữ phòng 30 phút", p.LyDoHuy);
        Assert.Empty(redis.Expiry);
        Assert.Empty(redis.Holds);
        Assert.Equal(1, redis.InvalidateCount); // tồn phòng được làm mới

        // Chạy lại: idempotent
        Assert.Equal(0, await HoldExpiryService.DonAsync(c, redis, DateTimeOffset.Now, 30));
    }

    [Fact]
    public async Task HoldHetHan_KhongDungPhieuDaCoc()
    {
        var db = await SeedPhieuAsync(TrangThaiPhieuDat.DA_XAC_NHAN, DateTime.Now);
        var redis = new FakeHotelRedis { Expiry = { ["BK1"] = DateTimeOffset.Now.AddMinutes(-1) } };
        await using var c = TaoContext(db);

        Assert.Equal(0, await HoldExpiryService.DonAsync(c, redis, DateTimeOffset.Now, 30));

        await using var kt = TaoContext(db);
        Assert.Equal(TrangThaiPhieuDat.DA_XAC_NHAN, (await kt.PhieuDatPhongs.AsNoTracking().FirstAsync()).TrangThai);
        Assert.Empty(redis.Expiry); // chỉ dọn key
    }

    // ---------- (d) Redis lỗi / không có ----------
    [Fact]
    public async Task RedisKhongKetNoiDuoc_LuongCuVanChay()
    {
        var sp = new ServiceCollection()
            .AddLogging()
            .AddNoSqlStores(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["Redis:Port"] = "1" }).Build())
            .BuildServiceProvider();
        var redis = sp.GetRequiredService<IHotelRedis>(); // HotelRedis thật nhưng cổng sai
        var opts = Options.Create(new RedisOptions { Port = 1 });

        var db = await SeedTaiKhoanAsync();
        await using var c = TaoContext(db);
        var svc = new AuthService(c, new FakeTokenService(), NullLogger<AuthService>.Instance, redis, opts);
        var ok = await svc.LoginAsync(new LoginRequest { TenDangNhap = "0900000009", MatKhau = "Dung12345" });
        Assert.NotNull(ok.AccessToken);

        var db2 = await SeedPhongAsync();
        await using var c2 = TaoContext(db2, new RedisSyncInterceptor(redis, opts));
        var rt = new RoomTypeService(c2, null!, null!, redis, opts, new AvailabilityCacheInfo());
        var nhan = DateOnly.FromDateTime(DateTime.Now).AddDays(3);
        var kq = await rt.GetAvailabilityAsync(nhan, nhan.AddDays(1), 2);
        Assert.Equal(1, kq[0].SoPhongTrong);
        c2.Khachs.Add(new Khach { MaKhach = "KH9", HoTen = "B", SoDT = "0900000002" });
        await c2.SaveChangesAsync(); // interceptor gặp Redis lỗi vẫn không ném
    }
}
