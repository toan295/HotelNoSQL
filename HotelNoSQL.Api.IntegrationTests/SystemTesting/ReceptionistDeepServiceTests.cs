using System.Net;
using System.Net.Http.Headers;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistDeepServiceTests : ReceptionistDeep2Base
{
    public ReceptionistDeepServiceTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private static string UrlDv(string pn, string phong) => $"{UrlLuot(pn, phong)}/services";

    private Task<KetQua> GhiAsync(string pn, string phong, string? maDV, int soLuong = 1, AuthenticationHeaderValue? auth = null, bool khongToken = false)
        => ThuAsync(HttpMethod.Post, UrlDv(pn, phong), khongToken ? null : auth ?? AuthLeTan, new { maDV, soLuong });

    private Task<KetQua> GhiGoiAsync(string pn, string phong, string? maGoi, int soLuong = 1)
        => ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, phong)}/service-packages", AuthLeTan, new { maGoi, soLuong });

    private Task<KetQua> HuyAsync(string pn, string phong, int ma, string? lyDo, AuthenticationHeaderValue? auth = null, bool khongToken = false)
        => ThuAsync(HttpMethod.Delete, $"{UrlDv(pn, phong)}/{ma}" + (lyDo is null ? "" : "?lyDo=" + Uri.EscapeDataString(lyDo)), khongToken ? null : auth ?? AuthLeTan);

    private async Task<List<StayServiceUsageDto>> DanhSachAsync(string pn, string phong)
        => await LayAsync<List<StayServiceUsageDto>>(UrlDv(pn, phong), AuthLeTan);


}
