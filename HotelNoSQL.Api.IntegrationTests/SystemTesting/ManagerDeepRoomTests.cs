using System.Net;
using System.Net.Http.Headers;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Rooms;
using HotelNoSQL.Api.DTOs.Stays;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerDeepRoomTests : ManagerDeepBase
{
    public ManagerDeepRoomTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string Hk = "/api/v1/housekeeping";
    private const string MatKhauNv = "DeepTest@2026";

    private Task<KetQua> DoiTinhTrangAsync(string maPhong, string tinhTrang, AuthenticationHeaderValue auth, string? ghiChu = null, string? tinhTrangCu = null, bool tuThemLyDo = true)
        => ThuAsync(HttpMethod.Patch, $"/api/v1/rooms/{maPhong}/status", auth,
            new { tinhTrang, ghiChu = ghiChu ?? (tuThemLyDo && tinhTrang == "VD" ? "Thử nghiệm: đưa phòng về bẩn" : null), tinhTrangCu });

    private async Task<string> TaoPhongVDAsync(string tenLoai, string tenPhong)
    {
        var (_, phongs) = await TaoLoaiPhongGiaAsync(tenLoai, 500_000m, tenPhong);
        Assert.Equal(HttpStatusCode.OK, (await DoiTinhTrangAsync(phongs[0], "VD", AuthBuongPhong)).Status);
        return phongs[0];
    }







    [Fact]
    public async Task SD08_DongThoi_DoiTinhTrangCungMotPhong_ChiMotLanThanhCong()
    {
        await DangNhapCacVaiTroAsync();
        var (_, ds) = await TaoLoaiPhongGiaAsync("DEEP SD3", 500_000m, "D9800", "D9801");

        var kq = await ChayDongThoiAsync(5, i => GuiAsync(HttpMethod.Patch, $"/api/v1/rooms/{ds[0]}/status", AuthQuanLy, new { tinhTrang = "VI", tinhTrangCu = "VC" }));
        KhangBang("SD-08a số lần thành công (có tinhTrangCu)", 1, kq.Count(x => x.Status == HttpStatusCode.OK), MoTa(kq));
        Khang("SD-08b", kq.All(x => x.Status is HttpStatusCode.OK or HttpStatusCode.Conflict), $"phần còn lại 409, không 500:\n{MoTa(kq)}");
        var kq2 = await ChayDongThoiAsync(5, i => GuiAsync(HttpMethod.Patch, $"/api/v1/rooms/{ds[1]}/status", AuthQuanLy, new { tinhTrang = "VI" }));
        KhangBang("SD-08c số lần thành công (không có tinhTrangCu)", 1, kq2.Count(x => x.Status == HttpStatusCode.OK), MoTa(kq2));
        Khang("SD-08d", kq2.All(x => x.Status is HttpStatusCode.OK or HttpStatusCode.UnprocessableEntity), $"phần còn lại 422:\n{MoTa(kq2)}");
        foreach (var p in ds)
        {
            var ls = await LichSuPhongAsync(p);
            KhangBang($"SD-08e lịch sử VC→VI của {p}", 1, ls.Count(x => x.TuTinhTrang == "VC" && x.DenTinhTrang == "VI"));
        }
        KetThuc();
    }

    [Fact]
    public async Task SD09_KyTuDacBiet_TrongLyDoVaTenPhong_KhongLamHongDuLieu()
    {
        await DangNhapCacVaiTroAsync();
        var (_, ds) = await TaoLoaiPhongGiaAsync("DEEP SD4", 500_000m, "D9802");
        const string lyDo = "<script>alert('x')</script> & \"nháy kép\" 'nháy đơn' ❤ Tiếng Việt có dấu \\ /";
        Mong("SD-09a khóa phòng với ký tự đặc biệt", await DoiTinhTrangAsync(ds[0], "OOO", AuthQuanLy, lyDo), HttpStatusCode.OK);
        var r = await LayPhongAsync(ds[0]);
        KhangBang("SD-09b lý do trả về nguyên văn", lyDo, r.LyDoTinhTrang);
        var dt = await LayAsync<RoomDetailDto>($"/api/v1/rooms/{ds[0]}/detail", AuthQuanLy);
        KhangBang("SD-09c chi tiết trả về nguyên văn", lyDo, dt.LyDoTinhTrang);
        var ho = await LichSuPhongAsync(ds[0]);
        KhangBang("SD-09d lịch sử trả về nguyên văn", lyDo, ho[0].LyDo);
        var tao = await ThuAsync(HttpMethod.Post, "/api/v1/rooms", AuthQuanLy, new { tenPhong = "<b>x</b>", tang = 7, maLoai = (await LayPhongAsync(ds[0])).MaLoai });
        MongLoi4xx("SD-09e tên phòng chứa thẻ HTML phải bị từ chối", tao);
        KetThuc();
    }
}
