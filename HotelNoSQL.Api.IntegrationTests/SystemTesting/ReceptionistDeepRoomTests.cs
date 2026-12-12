using System.Net;
using HotelNoSQL.Api.DTOs.Rooms;
using HotelNoSQL.Api.DTOs.Stays;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistDeepRoomTests : ManagerDeepBase
{
    public ReceptionistDeepRoomTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string Hk = "/api/v1/housekeeping";
    private const string Rc = "/api/v1/room-checks";
    private const string Rooms = "/api/v1/rooms";

    private async Task<RoomDetailDto> ChiTietAsync(string maPhong) => await LayAsync<RoomDetailDto>($"{Rooms}/{maPhong}/detail", AuthLeTan);
    private async Task<RoomDto> PhongAsync(string maPhong) => (await LayAsync<List<RoomDto>>(Rooms, AuthLeTan)).Single(x => x.MaPhong == maPhong);






    [Fact]
    public async Task LTSD03_MaPhongBatThuong_KhongLoi500()
    {
        await DangNhapCacVaiTroAsync();
        foreach (var ma in new[] { "%27", "%25", "P%20%20", "%3Cscript%3E", "..%2F..%2Fetc", new string('P', 400), "P101;DROP", "p101" })
        {
            foreach (var duoi in new[] { "detail" })
            {
                var kq = await ThuAsync(HttpMethod.Get, $"{Rooms}/{ma}/{duoi}", AuthLeTan);
                Khang($"SD-03 {ma.Take(12).Aggregate("", (a, c) => a + c)}/{duoi}", (int)kq.Status is >= 400 and < 500 || (ma == "p101" && kq.Status == HttpStatusCode.OK), $"mong 4xx, nhận {(int)kq.Status}: {Cat(kq.Raw, 160)}");
            }
        }
        MongLoi4xx("SD-03b catalog tầng không phải số", await ThuAsync(HttpMethod.Get, $"{Rooms}/catalog?tang=abc", AuthLeTan));
        KetThuc();
    }
}
