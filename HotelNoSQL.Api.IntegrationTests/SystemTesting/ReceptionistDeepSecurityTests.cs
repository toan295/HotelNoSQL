using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Bookings;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistDeepSecurityTests : ManagerDeepBase
{
    public ReceptionistDeepSecurityTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private async Task<(string MaNV, AuthenticationHeaderValue Auth, string Token)> TaoLeTanAsync(string tenDN, string soDT)
    {
        var (maNV, _) = await TaoNhanVienAsync("LE_TAN", tenDN, soDT);
        var auth = await DangNhapAsync(tenDN, "DeepTest@2026");
        return (maNV, auth, auth.Parameter!);
    }

    [Fact]
    public async Task LTBM03_GanThuaTruong_VaBodyQuaLon()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("TL BM3", 500_000m, "TL811", "TL812", "TL813");
        var khach = await TaoKhachAsync(AuthLeTan, "0388600011");
        var d = HomNay.AddDays(25);

        var raw = $"{{\"loaiDatPhong\":\"CA_NHAN\",\"maKhach\":\"{khach}\",\"ngayDonDuKien\":\"{d:yyyy-MM-dd}\",\"ngayTraDuKien\":\"{d.AddDays(1):yyyy-MM-dd}\",\"phongCanDat\":[{{\"maLoai\":\"{maLoai}\",\"soLuong\":1}}]," +
                  "\"trangThai\":\"DA_XAC_NHAN\",\"tienCoc\":0,\"nguonDat\":\"WEBSITE\",\"ngayHuy\":\"2020-01-01\",\"huyBoi\":\"quanly\",\"nguoiNhanCoc\":\"quanly\",\"soTienHoanCoc\":999999}";
        var kq = await ThuAsync(HttpMethod.Post, "/api/v1/bookings", AuthLeTan, raw: raw);
        Mong("BM-03a đặt phòng kèm trường thừa", kq, HttpStatusCode.Created);
        if (kq.Status == HttpStatusCode.Created)
        {
            var b = kq.Doc<BookingDto>()!;
            KhangBang("BM-03a", "CHO_XAC_NHAN", b.TrangThai, "trạng thái không do client quyết định");
            Khang("BM-03a", b.TienCoc > 0, "tiền cọc không do client quyết định");
            KhangBang("BM-03a", "QUAY_LE_TAN", b.NguonDat, "nguồn đặt không do client quyết định");
            KhangBang("BM-03a", 0m, b.SoTienHoanCoc, "số tiền hoàn không do client quyết định");
            Khang("BM-03a", b.NgayHuy is null && b.HuyBoi is null, "không có thông tin hủy");
        }

        var lon = new string('a', 600 * 1024);
        var qua = await ThuAsync(HttpMethod.Post, "/api/v1/guests", AuthLeTan, raw: $"{{\"hoTen\":\"{lon}\",\"soDT\":\"0388600099\"}}");
        Khang("BM-03c", (int)qua.Status is >= 400 and < 500, $"body 600KB phải bị từ chối 4xx, nhận {(int)qua.Status}");

        var sau = new string('[', 5000) + new string(']', 5000);
        var s = await ThuAsync(HttpMethod.Post, "/api/v1/guests", AuthLeTan, raw: sau);
        Khang("BM-03d", (int)s.Status is >= 400 and < 500, $"JSON lồng 5000 cấp phải bị từ chối 4xx, nhận {(int)s.Status}");

        KetThuc();
    }
}
