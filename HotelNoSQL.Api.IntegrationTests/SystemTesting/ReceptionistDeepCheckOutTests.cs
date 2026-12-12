using System.Net;
using System.Net.Http.Headers;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistDeepCheckOutTests : ReceptionistDeep2Base
{
    public ReceptionistDeepCheckOutTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private Task<KetQua> TraAsync(string pn, string phong, object? body = null, AuthenticationHeaderValue? auth = null, bool khongToken = false)
        => ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, phong)}/check-out", khongToken ? null : auth ?? AuthLeTan, body ?? new { });

    private Task<KetQua> InfoAsync(string pn, string phong, AuthenticationHeaderValue? auth = null, bool khongToken = false, string query = "")
        => ThuAsync(HttpMethod.Get, $"{UrlLuot(pn, phong)}/check-out-info{query}", khongToken ? null : auth ?? AuthLeTan);


}
