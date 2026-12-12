using System.Net;
using HotelNoSQL.Api.DTOs.Bookings;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistBookingTests : ManagerTestBase
{
    public ReceptionistBookingTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private Task<HttpResponseMessage> SuaAsync(System.Net.Http.Headers.AuthenticationHeaderValue auth, string maPhieu, UpdateBookingRequest body)
        => GuiAsync(HttpMethod.Put, $"/api/v1/bookings/{maPhieu}", auth, body);

    [Fact]
    public async Task LeTanDoiPhong_ChiDinhPhongCuThe_TinhGiaTheoPhongMoi_ChiTietNhatKy()
    {
        await DangNhapCacVaiTroAsync();
        var (loaiA, phongA) = await TaoLoaiPhongGiaAsync("LT Đặt đổi A", 400_000m, "9131", "9134");
        var (loaiB, phongB) = await TaoLoaiPhongGiaAsync("LT Đặt đổi B", 900_000m, "9132", "9133");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0393001002");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, maKhach, loaiA, 1, HomNay.AddDays(30), HomNay.AddDays(32));
        var phongCu = phieu.PhongDaGiu.Single().MaPhong;
        var phongMoi = phongA.Single(x => x != phongCu);
        Assert.Equal(800_000m, phieu.TongTienDuKien);

        await DocLoiAsync(await SuaAsync(AuthLeTan, phieu.MaPhieuDat, new UpdateBookingRequest
        {
            DoiPhong = new() { new() { MaPhongCu = phongCu, MaPhongMoi = phongB[1] } },
            LyDo = "Khách muốn phòng rộng hơn"
        }), HttpStatusCode.Conflict, "DOI_KHAC_LOAI_PHONG");
        Assert.Equal(phongCu, Assert.Single((await LayAsync<BookingDto>($"/api/v1/bookings/{phieu.MaPhieuDat}", AuthLeTan)).PhongDaGiu).MaPhong);

        var sau = await DocDataAsync<BookingDto>(await SuaAsync(AuthLeTan, phieu.MaPhieuDat, new UpdateBookingRequest
        {
            DoiPhong = new() { new() { MaPhongCu = phongCu, MaPhongMoi = phongMoi } },
            LyDo = "Khách muốn phòng tầng cao"
        }), HttpStatusCode.OK);
        var giu = Assert.Single(sau.PhongDaGiu);
        Assert.Equal(phongMoi, giu.MaPhong);
        Assert.Equal(loaiA, giu.MaLoai);
        Assert.Equal(800_000m, sau.TongTienDuKien);
        Assert.Equal(HomNay.AddDays(30), sau.NgayDonDuKien);

        var phieu2 = await TaoPhieuDatAsync(AuthLeTan, await TaoKhachAsync(AuthLeTan, "0393001092"), loaiA, 1, HomNay.AddDays(30), HomNay.AddDays(32));
        Assert.Equal(phongCu, phieu2.PhongDaGiu.Single().MaPhong);

        var dong = Assert.Single(await NhatKyAsync($"q={phieu.MaPhieuDat}"), x => x.HanhDong == "SUA_DAT_PHONG");
        Assert.Contains($"phong={phongCu}->{phongMoi}", dong.ChiTiet);
        Assert.NotNull(loaiB);
    }

    [Fact]
    public async Task LeTanDoiPhongTheoLoai_HeThongChonPhongTrongCungLoai_VaTuChoiKhiKhongDuHoacKhacLoai()
    {
        await DangNhapCacVaiTroAsync();
        var (loaiA, phongsA) = await TaoLoaiPhongGiaAsync("LT Đặt loại A", 400_000m, "9141", "9143");
        var (loaiB, _) = await TaoLoaiPhongGiaAsync("LT Đặt loại B", 600_000m, "9142");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0393001003");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, maKhach, loaiA, 1, HomNay.AddDays(35), HomNay.AddDays(36));
        var phongA = phieu.PhongDaGiu.Single().MaPhong;
        await XacNhanCocAsync(AuthLeTan, phieu.MaPhieuDat);

        await DocLoiAsync(await SuaAsync(AuthLeTan, phieu.MaPhieuDat, new UpdateBookingRequest
        {
            DoiPhong = new() { new() { MaPhongCu = phongA, MaLoaiMoi = loaiB } },
            LyDo = "Đổi loại theo yêu cầu khách"
        }), HttpStatusCode.Conflict, "DOI_KHAC_LOAI_PHONG");

        var sau = await DocDataAsync<BookingDto>(await SuaAsync(AuthLeTan, phieu.MaPhieuDat, new UpdateBookingRequest
        {
            DoiPhong = new() { new() { MaPhongCu = phongA, MaLoaiMoi = loaiA } },
            LyDo = "Khách muốn đổi phòng"
        }), HttpStatusCode.OK);
        Assert.Equal(phongsA.Single(x => x != phongA), Assert.Single(sau.PhongDaGiu).MaPhong);
        Assert.Equal(400_000m, sau.TongTienDuKien);

        var phieu2 = await TaoPhieuDatAsync(AuthLeTan, maKhach, loaiA, 1, HomNay.AddDays(35), HomNay.AddDays(36));
        Assert.Equal(phongA, phieu2.PhongDaGiu.Single().MaPhong);
        await DocLoiAsync(await SuaAsync(AuthLeTan, phieu2.MaPhieuDat, new UpdateBookingRequest
        {
            DoiPhong = new() { new() { MaPhongCu = phieu2.PhongDaGiu.Single().MaPhong, MaLoaiMoi = loaiA } },
            LyDo = "Thử"
        }), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        Assert.Equal(loaiA, (await LayAsync<BookingDto>($"/api/v1/bookings/{phieu2.MaPhieuDat}", AuthLeTan)).PhongDaGiu.Single().MaLoai);
    }

    [Fact]
    public async Task SuaPhieu_DauVaoSai_VaTrangThaiKhongChoPhep()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT Đặt lỗi", 400_000m, "9151", "9152");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0393001004");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(40), HomNay.AddDays(41));
        var phongGiu = phieu.PhongDaGiu.Single().MaPhong;
        var phongKhac = phongs.Single(x => x != phongGiu);

        await DocLoiAsync(await SuaAsync(AuthLeTan, phieu.MaPhieuDat, new UpdateBookingRequest { DoiPhong = new() { new() { MaPhongCu = phongGiu } }, LyDo = "x" }), HttpStatusCode.BadRequest, "CHON_PHONG_HOAC_LOAI");
        await DocLoiAsync(await SuaAsync(AuthLeTan, phieu.MaPhieuDat, new UpdateBookingRequest { DoiPhong = new() { new() { MaPhongCu = phongGiu, MaPhongMoi = phongKhac, MaLoaiMoi = maLoai } }, LyDo = "x" }), HttpStatusCode.BadRequest, "CHON_PHONG_HOAC_LOAI");
        await DocLoiAsync(await SuaAsync(AuthLeTan, phieu.MaPhieuDat, new UpdateBookingRequest { DoiPhong = new() { new() { MaPhongCu = phongKhac, MaPhongMoi = phongGiu } }, LyDo = "x" }), HttpStatusCode.BadRequest, "PHONG_KHONG_THUOC_PHIEU_DAT");
        await DocLoiAsync(await SuaAsync(AuthLeTan, phieu.MaPhieuDat, new UpdateBookingRequest { DoiPhong = new() { new() { MaPhongCu = phongGiu, MaPhongMoi = phongGiu } }, LyDo = "x" }), HttpStatusCode.Conflict, "PHONG_DA_TRONG_PHIEU");
        await DocLoiAsync(await SuaAsync(AuthLeTan, phieu.MaPhieuDat, new UpdateBookingRequest { DoiPhong = new() { new() { MaPhongCu = phongGiu, MaPhongMoi = "P0000" } }, LyDo = "x" }), HttpStatusCode.NotFound, "KHONG_TIM_THAY_PHONG");
        await DocLoiAsync(await SuaAsync(AuthLeTan, phieu.MaPhieuDat, new UpdateBookingRequest { DoiPhong = new() { new() { MaPhongCu = phongGiu, MaLoaiMoi = "LP-KHONG-CO" } }, LyDo = "x" }), HttpStatusCode.Conflict, "DOI_KHAC_LOAI_PHONG");

        await GuiAsync(HttpMethod.Patch, $"/api/v1/rooms/{phongKhac}/status", AuthQuanLy, new { tinhTrang = "OOO", ghiChu = "Hỏng khóa" });
        await DocLoiAsync(await SuaAsync(AuthLeTan, phieu.MaPhieuDat, new UpdateBookingRequest { DoiPhong = new() { new() { MaPhongCu = phongGiu, MaPhongMoi = phongKhac } }, LyDo = "x" }), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        await GuiAsync(HttpMethod.Patch, $"/api/v1/rooms/{phongKhac}/status", AuthQuanLy, new { tinhTrang = "VD", ghiChu = "Sửa xong" });

        var daHuy = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(45), HomNay.AddDays(46));
        await DocDataAsync<CancelBookingResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{daHuy.MaPhieuDat}/cancel", AuthLeTan, new CancelBookingRequest { LyDo = "Khách hủy" }), HttpStatusCode.OK);
        await DocLoiAsync(await SuaAsync(AuthLeTan, daHuy.MaPhieuDat, new UpdateBookingRequest { NgayTraDuKien = HomNay.AddDays(47), LyDo = "x" }), HttpStatusCode.Conflict, "TRANG_THAI_KHONG_HOP_LE");

        Assert.DoesNotContain(await NhatKyAsync($"q={phieu.MaPhieuDat}"), x => x.HanhDong == "SUA_DAT_PHONG");
    }

    [Fact]
    public async Task KhachDiCung_KhachHangChiXemCuaMinh_KhongThemXoaDuoc()
    {
        await DangNhapCacVaiTroAsync();
        var authKhach = await DangNhapAsync("0905123456");
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("LT Đi cùng khách", 400_000m, "9172");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, "KH01", maLoai, 1, HomNay.AddDays(60), HomNay.AddDays(61));
        var url = $"/api/v1/bookings/{phieu.MaPhieuDat}/guests";
        var them = await DocDataAsync<CompanionDto>(await GuiAsync(HttpMethod.Post, url, AuthLeTan, new AddCompanionRequest { HoTen = "Người thân" }), HttpStatusCode.Created);

        Assert.Single(await LayAsync<List<CompanionDto>>(url, authKhach));
        Assert.Single((await LayAsync<BookingDto>($"/api/v1/bookings/{phieu.MaPhieuDat}", authKhach)).KhachDiCung);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Post, url, authKhach, new AddCompanionRequest { HoTen = "Kẻ lạ" }));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Delete, $"{url}/{them.MaKhachDiCung}", authKhach));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task DoiPhong_HaiLeTanCungDoiSangMotPhong_ChiMotNguoiThanhCong()
    {
        await DangNhapCacVaiTroAsync();
        var (loaiA, phongA) = await TaoLoaiPhongGiaAsync("LT Đồng thời A", 400_000m, "9173", "9174", "9175");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0393001007");
        var p1 = await TaoPhieuDatAsync(AuthLeTan, maKhach, loaiA, 1, HomNay.AddDays(70), HomNay.AddDays(71));
        await XacNhanCocAsync(AuthLeTan, p1.MaPhieuDat);
        var p2 = await TaoPhieuDatAsync(AuthLeTan, maKhach, loaiA, 1, HomNay.AddDays(70), HomNay.AddDays(71));
        await XacNhanCocAsync(AuthLeTan, p2.MaPhieuDat);
        var phieus = new[] { p1, p2 };
        var phongMuc = new[] { phongA.Single(x => x != p1.PhongDaGiu.Single().MaPhong && x != p2.PhongDaGiu.Single().MaPhong) };

        var kq = await ChayDongThoiAsync(2, i => SuaAsync(AuthLeTan, phieus[i].MaPhieuDat, new UpdateBookingRequest
        {
            DoiPhong = new() { new() { MaPhongCu = phieus[i].PhongDaGiu.Single().MaPhong, MaPhongMoi = phongMuc.Single() } },
            LyDo = "Cùng muốn phòng đích"
        }));
        Assert.True(kq.Count(x => x.Status == HttpStatusCode.OK) == 1 && kq.Count(x => x.Status == HttpStatusCode.Conflict) == 1, MoTa(kq));

        var giu = new List<string>();
        foreach (var p in phieus) giu.Add((await LayAsync<BookingDto>($"/api/v1/bookings/{p.MaPhieuDat}", AuthLeTan)).PhongDaGiu.Single().MaPhong);
        Assert.Single(giu, x => x == phongMuc.Single());
        Assert.Equal(2, giu.Distinct().Count());
        Assert.NotNull(phongA);
    }

    [Fact]
    public async Task KhachDiCung_KhongVuotSucChuaToiDaCuaPhong()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT Đi cùng max", 400_000m, "9171");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0393001006");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(55), HomNay.AddDays(56));
        var url = $"/api/v1/bookings/{phieu.MaPhieuDat}/guests";
        for (var i = 1; i <= 2; i++)
            await DocDataAsync<CompanionDto>(await GuiAsync(HttpMethod.Post, url, AuthLeTan, new AddCompanionRequest { HoTen = $"Khách {i}" }), HttpStatusCode.Created);
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, url, AuthLeTan, new AddCompanionRequest { HoTen = "Khách 3" }), HttpStatusCode.Conflict, "QUA_SUC_CHUA");
        Assert.Equal(2, (await LayAsync<List<CompanionDto>>(url, AuthLeTan)).Count);

        var ds = await LayAsync<List<CompanionDto>>(url, AuthLeTan);
        Assert.Equal(HttpStatusCode.NoContent, await StatusAsync(HttpMethod.Delete, $"{url}/{ds[0].MaKhachDiCung}", AuthLeTan));
        await DocDataAsync<CompanionDto>(await GuiAsync(HttpMethod.Post, url, AuthLeTan, new AddCompanionRequest { HoTen = "Khách 3" }), HttpStatusCode.Created);
        Assert.NotEmpty(phongs);
    }

    [Fact]
    public async Task KhachDiCung_NhieuPhong_SucChuaCongGopVaTheoTungPhong()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT Đi cùng 2 phòng", 400_000m, "9176", "9177");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0393001008");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 2, HomNay.AddDays(55), HomNay.AddDays(56));
        var url = $"/api/v1/bookings/{phieu.MaPhieuDat}/guests";
        var p1 = phieu.PhongDaGiu.First().MaPhong;
        for (var i = 1; i <= 3; i++)
            await DocDataAsync<CompanionDto>(await GuiAsync(HttpMethod.Post, url, AuthLeTan, new AddCompanionRequest { HoTen = $"Vào phòng 1 - {i}", MaPhong = p1 }), HttpStatusCode.Created);
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, url, AuthLeTan, new AddCompanionRequest { HoTen = "Thừa phòng 1", MaPhong = p1 }), HttpStatusCode.Conflict, "QUA_SUC_CHUA_PHONG");
        for (var i = 1; i <= 2; i++)
            await DocDataAsync<CompanionDto>(await GuiAsync(HttpMethod.Post, url, AuthLeTan, new AddCompanionRequest { HoTen = $"Chưa xếp {i}" }), HttpStatusCode.Created);
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, url, AuthLeTan, new AddCompanionRequest { HoTen = "Người thứ 7" }), HttpStatusCode.Conflict, "QUA_SUC_CHUA");
        Assert.NotEmpty(phongs);
    }
}
