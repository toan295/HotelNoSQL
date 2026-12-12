using HotelNoSQL.Api.Middlewares;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.NoSql;

public class RedisHoldDto
{
    public string MaPhieuDat { get; set; } = null!;
    public string? MaKhach { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public long SecondsLeft { get; set; }
}

public class RedisLoginLockDto
{
    public string User { get; set; } = null!;
    public long Fails { get; set; }
    public long SecondsLeft { get; set; }
    public bool Locked { get; set; }        // Fails >= LoginMaxFails
}

public class RedisOverviewDto
{
    public bool Up { get; set; }
    public List<RedisHoldDto> Holds { get; set; } = new();
    public List<RedisLoginLockDto> LoginLocks { get; set; } = new();
    public int AvailabilityKeys { get; set; }
}

/// <summary>Tổng quan Redis cho màn hình giám sát. Redis tắt/lỗi → Up=false và danh sách rỗng (không ném lỗi).</summary>
public class RedisOverviewService
{
    private readonly IHotelRedis _redis;
    private readonly RedisOptions _options;
    private readonly TimeProvider _clock;

    public RedisOverviewService(IHotelRedis redis, IOptions<RedisOptions> options, TimeProvider? clock = null)
    {
        _redis = redis;
        _options = options.Value;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<RedisOverviewDto> GetOverviewAsync()
    {
        var kq = new RedisOverviewDto { Up = _options.Enabled && await _redis.IsUpAsync() };
        if (!kq.Up) return kq;

        var bayGio = _clock.GetUtcNow();
        var holds = await _redis.ListHoldsAsync(100);
        kq.Holds = holds.Select(h => new RedisHoldDto
        {
            MaPhieuDat = h.MaPhieuDat, MaKhach = h.MaKhach, ExpiresAt = h.ExpiresAt,
            SecondsLeft = Math.Max(0, h.TtlSeconds ?? (long)Math.Ceiling((h.ExpiresAt - bayGio).TotalSeconds))
        }).ToList();

        var locks = await _redis.ListLoginLocksAsync(100);
        kq.LoginLocks = locks.Select(l => new RedisLoginLockDto
        {
            User = l.User, Fails = l.Fails, SecondsLeft = Math.Max(0, l.TtlSeconds ?? 0), Locked = l.Fails >= _options.LoginMaxFails
        }).OrderByDescending(x => x.Locked).ThenByDescending(x => x.Fails).ToList();

        kq.AvailabilityKeys = await _redis.CountAvailabilityKeysAsync();
        return kq;
    }

    /// <summary>Mở khóa tạm một tài khoản (xóa bộ đếm). Trả false nếu không có khóa (hoặc Redis tắt).</summary>
    public async Task<bool> UnlockAsync(string user)
    {
        user = (user ?? "").Trim();
        if (user.Length == 0 || user.Length > 100) throw new ApiException(400, "TEN_DANG_NHAP_KHONG_HOP_LE", "Tên đăng nhập không hợp lệ.", "user");
        return await _redis.UnlockLoginAsync(user);
    }
}
