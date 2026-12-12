using System.Net.Http;
using HotelNoSQL.Web.Models.Common;
using HotelNoSQL.Web.Services;

namespace HotelNoSQL.Clients.SystemTests;

public class ChongGuiTrungTests
{
    private static ApiResult<int> Ok(int v) => new() { Success = true, Data = v };

    [Fact]
    public async Task NhieuRequestCungKhoa_KhiTacVuDangChay_ChiChayMotLan_VaCungKetQua()
    {
        var khoa = $"cgt-chay-{Guid.NewGuid()}";
        var soLanChay = 0;
        var cho = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<ApiResult<int>> ThucHien() => Task.Run(async () => { Interlocked.Increment(ref soLanChay); await cho.Task; return Ok(7); });

        var cacLan = Enumerable.Range(0, 6).Select(_ => ChongGuiTrung.ChayAsync(khoa, ThucHien)).ToList();
        await Task.Delay(300);
        cho.SetResult();
        var ketQua = await Task.WhenAll(cacLan);

        Assert.Equal(1, soLanChay);
        Assert.All(ketQua, x => Assert.Equal(7, x.Data));
    }

    [Fact]
    public async Task SauKhiTacVuXong_KhoaDuocGiai_Phong_LanGuiSauChayMoi()
    {
        var khoa = $"cgt-xong-{Guid.NewGuid()}";
        var soLanChay = 0;
        Task<ApiResult<int>> ThucHien() { Interlocked.Increment(ref soLanChay); return Task.FromResult(Ok(1)); }

        await ChongGuiTrung.ChayAsync(khoa, ThucHien);
        await ChongGuiTrung.ChayAsync(khoa, ThucHien);

        Assert.Equal(2, soLanChay);
    }

    [Fact]
    public async Task TacVuNemLoi_KhoaVanDuocGiaiPhong_ChoPhepGuiLai()
    {
        var khoa = $"cgt-loi-{Guid.NewGuid()}";
        var soLanChay = 0;
        Task<ApiResult<int>> ThucHien() { Interlocked.Increment(ref soLanChay); throw new HttpRequestException("API tắt"); }

        await Assert.ThrowsAsync<HttpRequestException>(() => ChongGuiTrung.ChayAsync(khoa, ThucHien));
        await Assert.ThrowsAsync<HttpRequestException>(() => ChongGuiTrung.ChayAsync(khoa, ThucHien));

        Assert.Equal(2, soLanChay);
    }

    [Fact]
    public async Task KhoaKhacNhau_KhongAnhHuongNhau()
    {
        var a = $"cgt-a-{Guid.NewGuid()}";
        var b = $"cgt-b-{Guid.NewGuid()}";
        var soLanChay = 0;
        Task<ApiResult<int>> ThucHien() { Interlocked.Increment(ref soLanChay); return Task.FromResult(Ok(1)); }

        await Task.WhenAll(ChongGuiTrung.ChayAsync(a, ThucHien), ChongGuiTrung.ChayAsync(b, ThucHien));

        Assert.Equal(2, soLanChay);
    }
}
