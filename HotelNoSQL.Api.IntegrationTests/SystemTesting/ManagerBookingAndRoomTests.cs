using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Reports;
using HotelNoSQL.Api.DTOs.Rooms;
using HotelNoSQL.Api.DTOs.Stays;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerBookingAndRoomTests : ManagerTestBase
{
    private const string MatKhauKhach = "KhachMgr@2026";

    public ManagerBookingAndRoomTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }


    [Fact]
    public async Task KhoaPhong_KhongDuocKhiCoKhach_LichSuGhiCaNhanTraDoiPhong()
    {
        await DangNhapCacVaiTroAsync();
        var (_, phongs) = await TaoLoaiPhongGiaAsync("MGR Lịch sử", 500_000m, "9831", "9832");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0398990001");
        var nhan = await NhanPhongWalkInAsync(AuthLeTan, maKhach, phongs[0], 1);

        await DocLoiAsync(await GuiAsync(HttpMethod.Patch, $"/api/v1/rooms/{phongs[0]}/status", AuthQuanLy,
            new RoomStatusRequest { TinhTrang = "OOO", GhiChu = "Thử khóa phòng đang ở" }), HttpStatusCode.UnprocessableEntity, "INVALID_STATUS_TRANSITION");

        await DocDataAsync<ChangeRoomResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/stays/{nhan.MaPhieuNhan}/{phongs[0]}/change-room", AuthLeTan,
            new ChangeRoomRequest { MaPhongMoi = phongs[1], GhiChu = "Đổi phòng theo yêu cầu khách" }), HttpStatusCode.OK);
        await DocDataAsync<CheckOutResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/stays/{nhan.MaPhieuNhan}/{phongs[1]}/check-out", AuthLeTan, new { }), HttpStatusCode.OK);

        var lichSu0 = (await LichSuPhongAsync(phongs[0])).OrderBy(x => x.MaLichSu).ToList();
        Assert.Equal(new[] { "VC->OC", "OC->VD" }, lichSu0.Select(x => $"{x.TuTinhTrang}->{x.DenTinhTrang}").ToArray());
        Assert.Contains("Nhận phòng", lichSu0[0].LyDo);
        Assert.Contains("Đổi phòng", lichSu0[1].LyDo);
        Assert.All(lichSu0, x => Assert.Equal("letan", x.MaTaiKhoan));

        var lichSu1 = (await LichSuPhongAsync(phongs[1])).OrderBy(x => x.MaLichSu).ToList();
        Assert.Equal(new[] { "VC->OC", "OC->VD" }, lichSu1.Select(x => $"{x.TuTinhTrang}->{x.DenTinhTrang}").ToArray());
        Assert.Equal("Trả phòng", lichSu1[1].LyDo);

        await DocLoiAsync(await GuiAsync(HttpMethod.Delete, $"/api/v1/rooms/{phongs[0]}", AuthQuanLy), HttpStatusCode.Conflict, "PHONG_DANG_DUOC_SU_DUNG");

        await DocDataAsync<RoomDto>(await GuiAsync(HttpMethod.Patch, $"/api/v1/rooms/{phongs[1]}/status", AuthQuanLy,
            new RoomStatusRequest { TinhTrang = "OOO", GhiChu = "Sơn lại phòng" }), HttpStatusCode.OK);
        Assert.Equal("Sơn lại phòng", (await LayPhongAsync(phongs[1])).LyDoTinhTrang);
    }


    private async Task<AuthenticationHeaderValue> DangKyKhachAsync(string soDT)
    {
        var dangKy = await Client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest { HoTen = $"Khách MGR {soDT}", SoDT = soDT, Email = $"{soDT}@test.example.com", MatKhau = MatKhauKhach });
        Assert.Equal(HttpStatusCode.Created, dangKy.StatusCode);
        return await DangNhapAsync(soDT, MatKhauKhach);
    }

    [Fact]
    public async Task PhieuDat_NguonDatVaBoLoc_TheoNguonLoaiTrangThaiVaNgay()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("MGR Nguồn", 500_000m, "9841", "9842", "9843");
        var authKhach = await DangKyKhachAsync("0398991001");
        var maKhachQuay = await TaoKhachAsync(AuthLeTan, "0398991002");

        var qua = new BookingRoomRequest { MaLoai = maLoai, SoLuong = 1 };
        var phieuWeb = await DocDataAsync<BookingDto>(await GuiAsync(HttpMethod.Post, "/api/v1/bookings", authKhach, new CreateBookingRequest
        {
            LoaiDatPhong = "CA_NHAN", NgayDonDuKien = HomNay.AddDays(40), NgayTraDuKien = HomNay.AddDays(41), PhongCanDat = new List<BookingRoomRequest> { qua }
        }), HttpStatusCode.Created);
        var phieuQuay = await TaoPhieuDatAsync(AuthLeTan, maKhachQuay, maLoai, 1, HomNay.AddDays(40), HomNay.AddDays(41));
        var phieuDoan = await TaoPhieuDatAsync(AuthLeTan, maKhachQuay, maLoai, 2, HomNay.AddDays(45), HomNay.AddDays(47));
        Assert.Equal("WEBSITE", phieuWeb.NguonDat);
        Assert.Equal("QUAY_LE_TAN", phieuQuay.NguonDat);
        Assert.Equal("DOAN", phieuDoan.LoaiDatPhong);

        var web = await TimPhieuAsync($"nguon=WEBSITE&q={phieuWeb.MaPhieuDat}");
        Assert.Equal(phieuWeb.MaPhieuDat, Assert.Single(web).MaPhieuDat);
        Assert.Equal("WEBSITE", web[0].NguonDat);
        Assert.Empty(await TimPhieuAsync($"nguon=QUAY_LE_TAN&q={phieuWeb.MaPhieuDat}"));
        Assert.Equal(phieuQuay.MaPhieuDat, Assert.Single(await TimPhieuAsync($"nguon=QUAY_LE_TAN&q={phieuQuay.MaPhieuDat}")).MaPhieuDat);

        var doan = await TimPhieuAsync($"loaiDatPhong=DOAN&tuNgay={HomNay.AddDays(44):yyyy-MM-dd}&denNgay={HomNay.AddDays(46):yyyy-MM-dd}");
        Assert.Contains(doan, x => x.MaPhieuDat == phieuDoan.MaPhieuDat && x.SoPhong == 2);
        Assert.All(doan, x => Assert.Equal("DOAN", x.LoaiDatPhong));

        var choXacNhan = await TimPhieuAsync($"trangThai=CHO_XAC_NHAN&locTheoNgay=NGAY_DAT&tuNgay={HomNay:yyyy-MM-dd}&denNgay={HomNay:yyyy-MM-dd}");
        Assert.Contains(choXacNhan, x => x.MaPhieuDat == phieuWeb.MaPhieuDat);
        Assert.All(choXacNhan, x => Assert.Equal("CHO_XAC_NHAN", x.TrangThai));

        foreach (var (query, ma) in new[] { ("nguon=KHAC", "NGUON_KHONG_HOP_LE"), ("loaiDatPhong=KHAC", "LOAI_DAT_PHONG_KHONG_HOP_LE"),
                     ("trangThai=KHAC", "TRANG_THAI_KHONG_HOP_LE"), ("locTheoNgay=KHAC", "LOC_THEO_NGAY_KHONG_HOP_LE") })
            await DocLoiAsync(await GuiAsync(HttpMethod.Get, $"/api/v1/bookings?{query}", AuthQuanLy), HttpStatusCode.BadRequest, ma);
    }

    [Fact]
    public async Task KhongDen_KhongAoDungChoPhieuDaNhanPhong()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("MGR Đã đến", 500_000m, "9871");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0398994001");
        var phieu = await TaoPhieuDatDaXacNhanAsync(AuthLeTan, maKhach, maLoai, 1);
        await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/check-in", AuthLeTan, YeuCauNhanPhong(1, phongs[0])), HttpStatusCode.Created);

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/no-show", AuthQuanLy, new NoShowRequest()),
            HttpStatusCode.Conflict, "KHONG_THE_DANH_DAU_KHONG_DEN");
        Assert.DoesNotContain(await TimPhieuAsync("quaHanChuaNhan=true"), x => x.MaPhieuDat == phieu.MaPhieuDat);
    }

    [Fact]
    public async Task BaoCaoDatPhong_TheoNguonTrangThaiLoaiVaTyLeHuy()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("MGR Báo cáo đặt phòng", 500_000m, "9881", "9882", "9883");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0398995001");
        var authKhach = await DangKyKhachAsync("0398995002");
        var tuNgay = HomNay;
        string Url() => $"/api/v1/reports/bookings?from={tuNgay:yyyy-MM-dd}&to={HomNay:yyyy-MM-dd}";

        var truoc = await LayAsync<BookingReportDto>(Url(), AuthQuanLy);

        var web = await DocDataAsync<BookingDto>(await GuiAsync(HttpMethod.Post, "/api/v1/bookings", authKhach, new CreateBookingRequest
        {
            LoaiDatPhong = "CA_NHAN", NgayDonDuKien = HomNay.AddDays(50), NgayTraDuKien = HomNay.AddDays(51), PhongCanDat = new List<BookingRoomRequest> { new() { MaLoai = maLoai, SoLuong = 1 } }
        }), HttpStatusCode.Created);
        var doan = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 2, HomNay.AddDays(52), HomNay.AddDays(53));
        await XacNhanCocAsync(AuthLeTan, doan.MaPhieuDat);
        await DocDataAsync<CancelBookingResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{web.MaPhieuDat}/cancel", authKhach, new CancelBookingRequest()), HttpStatusCode.OK);

        var sau = await LayAsync<BookingReportDto>(Url(), AuthQuanLy);
        int Dem(BookingReportDto r, string nhom, string ma) => (nhom switch { "nguon" => r.TheoNguon, "loai" => r.TheoLoai, _ => r.TheoTrangThai }).Single(x => x.Ma == ma).SoLuong;

        Assert.Equal(2, sau.TongSoPhieu - truoc.TongSoPhieu);
        Assert.Equal(1, Dem(sau, "nguon", "WEBSITE") - Dem(truoc, "nguon", "WEBSITE"));
        Assert.Equal(1, Dem(sau, "nguon", "QUAY_LE_TAN") - Dem(truoc, "nguon", "QUAY_LE_TAN"));
        Assert.Equal(1, sau.SoPhieuDoan - truoc.SoPhieuDoan);
        Assert.Equal(2, sau.SoPhongDoan - truoc.SoPhongDoan);
        Assert.Equal(1, Dem(sau, "tt", "DA_HUY") - Dem(truoc, "tt", "DA_HUY"));
        Assert.Equal(1, Dem(sau, "tt", "DA_XAC_NHAN") - Dem(truoc, "tt", "DA_XAC_NHAN"));
        Assert.Equal(Math.Round(Dem(sau, "tt", "DA_HUY") * 100m / sau.TongSoPhieu, 2), sau.TyLeHuyPhanTram);
        Assert.Equal(sau.TongSoPhieu, sau.TheoTrangThai.Sum(x => x.SoLuong));
        Assert.Equal(sau.TongSoPhieu, sau.TheoNguon.Sum(x => x.SoLuong));
        Assert.Equal(sau.TongSoPhieu, sau.TheoLoai.Sum(x => x.SoLuong));
        Assert.Contains(sau.HuyGanDay, x => x.MaPhieuDat == web.MaPhieuDat && x.TrangThai == "DA_HUY");
    }
}
