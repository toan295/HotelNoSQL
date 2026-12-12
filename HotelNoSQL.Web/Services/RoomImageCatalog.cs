namespace HotelNoSQL.Web.Services;

public interface IRoomImageCatalog
{
    Task<string?> GetUrlAsync(string? slot);
}

public class RoomImageCatalog : IRoomImageCatalog
{
    private static readonly TimeSpan ThoiGianCache = TimeSpan.FromSeconds(10);
    private static readonly SemaphoreSlim Khoa = new(1, 1);
    private static Dictionary<string, string> _cache = new(StringComparer.OrdinalIgnoreCase);
    private static DateTime _hetHanLuc = DateTime.MinValue;

    private readonly ApiClient _apiClient;

    public RoomImageCatalog(ApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    public async Task<string?> GetUrlAsync(string? slot)
    {
        if (string.IsNullOrWhiteSpace(slot)) return null;
        await LamMoiNeuHetHanAsync();
        return _cache.TryGetValue(slot, out var url) ? url : null;
    }

    private async Task LamMoiNeuHetHanAsync()
    {
        if (DateTime.UtcNow < _hetHanLuc) return;

        await Khoa.WaitAsync();
        try
        {
            if (DateTime.UtcNow < _hetHanLuc) return;

            var moi = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var result = await _apiClient.GetAsync<List<RoomImageModel>>("api/v1/media/rooms");
                if (result.Success && result.Data is not null)
                {
                    foreach (var anh in result.Data)
                        moi[anh.Slot] = $"/media/rooms/{anh.TenFile}?v={anh.PhienBan}";
                }
            }
            catch (HttpRequestException)
            {
            }

            _cache = moi;
            _hetHanLuc = DateTime.UtcNow + ThoiGianCache;
        }
        finally
        {
            Khoa.Release();
        }
    }

    private class RoomImageModel
    {
        public string Slot { get; set; } = null!;
        public string TenFile { get; set; } = null!;
        public long PhienBan { get; set; }
    }
}
