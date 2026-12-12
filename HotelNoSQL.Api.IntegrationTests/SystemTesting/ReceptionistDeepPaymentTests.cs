using System.Net;
using System.Net.Http.Headers;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Payments;
using HotelNoSQL.Api.DTOs.Stays;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistDeepPaymentTests : ReceptionistDeep2Base
{
    public ReceptionistDeepPaymentTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private static string UrlThu(string hd) => $"/api/v1/invoices/{hd}/payments";

    private Task<KetQua> ThuTienAsync(string hd, string? hinhThuc, decimal soTien, string? maGD = null, AuthenticationHeaderValue? auth = null, bool khongToken = false)
        => ThuAsync(HttpMethod.Post, UrlThu(hd), khongToken ? null : auth ?? AuthLeTan, new { hinhThucThanhToan = hinhThuc, soTien, maGiaoDich = maGD });

    private Task<int> DemThanhToanAsync(string hd) => DocCsdlAsync(db => db.ChiTietThanhToans.CountAsync(x => x.MaHD == hd));

    private Task<decimal> TongDaThuAsync(string hd) => DocCsdlAsync(async db => (await db.ChiTietThanhToans.Where(x => x.MaHD == hd).SumAsync(x => (decimal?)x.SoTien)) ?? 0m);


}
