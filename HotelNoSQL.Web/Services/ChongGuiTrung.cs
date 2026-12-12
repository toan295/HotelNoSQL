using System.Collections.Concurrent;
using HotelNoSQL.Web.Models.Common;

namespace HotelNoSQL.Web.Services;

public static class ChongGuiTrung
{
    private static readonly TimeSpan ThoiGianTreoToiDa = TimeSpan.FromMinutes(2);

    private sealed class Muc<TRes>
    {
        public DateTime Luc { get; init; }
        public Lazy<Task<ApiResult<TRes>>> Viec { get; set; } = null!;
    }

    private static class Kho<TRes>
    {
        public static readonly ConcurrentDictionary<string, Muc<TRes>> Dang = new();
    }

    public static async Task<ApiResult<TRes>> ChayAsync<TRes>(string khoa, Func<Task<ApiResult<TRes>>> thucHien)
    {
        var kho = Kho<TRes>.Dang;
        var now = DateTime.UtcNow;
        foreach (var treo in kho.Where(x => now - x.Value.Luc > ThoiGianTreoToiDa).Select(x => x.Key).ToList())
            kho.TryRemove(treo, out _);

        var moi = new Muc<TRes> { Luc = now };
        moi.Viec = new Lazy<Task<ApiResult<TRes>>>(() => ChayRoiDonAsync(kho, khoa, moi, thucHien));
        var muc = kho.GetOrAdd(khoa, moi);
        return await muc.Viec.Value;
    }

    private static async Task<ApiResult<TRes>> ChayRoiDonAsync<TRes>(ConcurrentDictionary<string, Muc<TRes>> kho, string khoa, Muc<TRes> muc, Func<Task<ApiResult<TRes>>> thucHien)
    {
        try
        {
            return await thucHien();
        }
        finally
        {
            kho.TryRemove(new KeyValuePair<string, Muc<TRes>>(khoa, muc));
        }
    }
}
