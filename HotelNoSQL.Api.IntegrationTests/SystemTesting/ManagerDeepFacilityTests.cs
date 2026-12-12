using System.Net;
using System.Net.Http.Headers;
using HotelNoSQL.Api.DTOs.Facilities;
using HotelNoSQL.Api.DTOs.Reports;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerDeepFacilityTests : ManagerDeep3Base
{
    public ManagerDeepFacilityTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string F = "/api/v1/facilities";

    private Task<KetQua> TaoAsync(string ten, string? maPhong, int soLuong = 1, string tinhTrang = "TOT", string? lyDo = null, string? ghiChu = null, AuthenticationHeaderValue? auth = null)
        => ThuAsync(HttpMethod.Post, F, auth ?? AuthQuanLy, new { ten, soLuong, tinhTrang, maPhong, lyDo, ghiChu });

    private async Task<FacilityDto> TaoOkAsync(string ten, string? maPhong, int soLuong = 1, string tinhTrang = "TOT", string? lyDo = null)
    {
        var kq = await TaoAsync(ten, maPhong, soLuong, tinhTrang, lyDo);
        Assert.True(kq.Status == HttpStatusCode.Created, $"setup tạo thiết bị '{ten}': {(int)kq.Status} {kq.Raw}");
        return kq.Doc<FacilityDto>()!;
    }

    private Task<KetQua> SuaAsync(string maSo, string ten, int soLuong, string tinhTrang, string? lyDo = null, string? ghiChu = null)
        => ThuAsync(HttpMethod.Put, $"{F}/{maSo}", AuthQuanLy, new { ten, soLuong, tinhTrang, lyDo, ghiChu });

    private Task<KetQua> ChuyenAsync(string maSo, string? maPhongMoi, int? soLuong, string? lyDo = "Điều chuyển thử nghiệm")
        => ThuAsync(HttpMethod.Post, $"{F}/{maSo}/transfer", AuthQuanLy, new { maPhongMoi, soLuong, lyDo });

    private async Task<FacilityOverviewDto> TongQuanCsvcAsync() => (await GetAsync($"{F}/overview", AuthQuanLy)).Doc<FacilityOverviewDto>()!;

    private async Task<List<FacilityDto>> CuaPhongAsync(string maPhong)
        => (await GetAsync($"/api/v1/rooms/{maPhong}/facilities", AuthQuanLy)).Doc<List<FacilityDto>>()!;

    private async Task<(string MaLoai, List<string> Phongs)> TaoPhongsAsync(int soPhong)
        => await TaoLoaiPhongRiengAsync(AuthQuanLy, TenDuyNhat("D3 CSVC"), Enumerable.Range(0, soPhong).Select(_ => TenPhong()).ToArray());


}
