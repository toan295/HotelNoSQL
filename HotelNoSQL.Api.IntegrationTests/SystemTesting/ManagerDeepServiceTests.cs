using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Services;
using HotelNoSQL.Api.DTOs.Stays;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerDeepServiceTests : ManagerDeepBase
{
    public ManagerDeepServiceTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string S = "/api/v1/services";
    private const string GP = "/api/v1/service-packages";

    private static object Dv(string ten, long gia = 50_000, string donVi = "lượt", bool? hoatDong = null, string? nhom = null)
        => new { tenDV = ten, giaDV = gia, donViTinh = donVi, hoatDong, loaiDoanhThu = nhom };

    private async Task<ServiceDto> TaoDvAsync(string ten, long gia = 50_000, string donVi = "lượt", bool? hoatDong = null, string? nhom = null)
    {
        var kq = await ThuAsync(HttpMethod.Post, S, AuthQuanLy, Dv(ten, gia, donVi, hoatDong, nhom));
        Assert.True(kq.Status == HttpStatusCode.Created, $"setup tạo dịch vụ '{ten}': {(int)kq.Status} {kq.Raw}");
        return kq.Doc<ServiceDto>()!;
    }

    private async Task<ServiceCatalogItemDto> DongCatalogAsync(string maDV)
        => (await ThuAsync(HttpMethod.Get, $"{S}/catalog", AuthQuanLy)).Doc<ServiceCatalogDto>()!.DichVus.Single(x => x.MaDV == maDV);



}
