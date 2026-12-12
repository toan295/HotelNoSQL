using System.Net;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Api.DTOs.Guests;
using HotelNoSQL.Api.DTOs.Promotions;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ConcurrencyTests : SystemTestBase
{
    private const int SoRequestDongThoi = 8;

    public ConcurrencyTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }


    [Fact]
    public async Task CheckInBooking_CungPhieuCungPhong_NRequestDongThoi_ChiMotThanhCong()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var authLeTan = await DangNhapAsync("letan");
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8 CONC-01", "8101");
        var maKhach = await TaoKhachAsync(authLeTan, "0398000101");
        var phieu = await TaoPhieuDatDaXacNhanAsync(authLeTan, maKhach, maLoai, 1);
        var maPhong = phieu.PhongDaGiu.Single().MaPhong;

        var ketQua = await ChayDongThoiAsync(SoRequestDongThoi, _ =>
            GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/check-in", authLeTan, YeuCauNhanPhong(1, maPhong)));

        Assert.True(ketQua.Count(x => x.Status == HttpStatusCode.Created) == 1, MoTa(ketQua));
        Assert.True(ketQua.Where(x => x.Status != HttpStatusCode.Created).All(x => x.Status == HttpStatusCode.Conflict), MoTa(ketQua));

        var (soPhieuNhan, soChiTiet) = await DocCsdlAsync(async db => (
            await db.PhieuNhanPhongs.CountAsync(x => x.MaPhieuDat == phieu.MaPhieuDat),
            await db.ChiTietPhieuNhans.CountAsync(x => x.MaPhong == maPhong && x.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O)));
        Assert.Equal(1, soPhieuNhan);
        Assert.Equal(1, soChiTiet);
    }

    [Fact]
    public async Task CheckInBooking_DoanNhieuPhong_NhanRiengTungPhongDongThoi_ChungMotPhieuNhan()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var authLeTan = await DangNhapAsync("letan");

        for (var vong = 1; vong <= 3; vong++)
        {
            var tenPhongs = Enumerable.Range(1, 4).Select(i => $"82{vong}{i}").ToArray();
            var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, $"K8 CONC-02 v{vong}", tenPhongs);
            var maKhach = await TaoKhachAsync(authLeTan, $"039800020{vong}");
            var phieu = await TaoPhieuDatDaXacNhanAsync(authLeTan, maKhach, maLoai, 4);
            var phongs = phieu.PhongDaGiu.Select(x => x.MaPhong).ToList();

            var ketQua = await ChayDongThoiAsync(phongs.Count, i =>
                GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/check-in", authLeTan, YeuCauNhanPhong(1, phongs[i])));

            Assert.True(ketQua.All(x => x.Status == HttpStatusCode.Created), $"Vòng {vong}:{Environment.NewLine}{MoTa(ketQua)}");

            var (maPhieuNhans, soChiTiet, trangThai) = await DocCsdlAsync(async db => (
                await db.PhieuNhanPhongs.Where(x => x.MaPhieuDat == phieu.MaPhieuDat).Select(x => x.MaPhieuNhan).ToListAsync(),
                await db.ChiTietPhieuNhans.CountAsync(x => phongs.Contains(x.MaPhong) && x.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O),
                await db.PhieuDatPhongs.Where(x => x.MaPhieuDat == phieu.MaPhieuDat).Select(x => x.TrangThai).SingleAsync()));

            Assert.Single(maPhieuNhans);
            Assert.Equal(4, soChiTiet);
            Assert.Equal(TrangThaiPhieuDat.DA_NHAN_PHONG, trangThai);
        }
    }

    [Fact]
    public async Task WalkIn_CungMotPhong_NKhachDongThoi_ChiMotThanhCong()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var authLeTan = await DangNhapAsync("letan");
        var (_, maPhongs) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8 CONC-03", "8301");
        var maPhong = maPhongs.Single();

        var maKhachs = new List<string>();
        for (var i = 0; i < SoRequestDongThoi; i++)
            maKhachs.Add(await TaoKhachAsync(authLeTan, $"03980003{i:00}"));

        var ketQua = await ChayDongThoiAsync(SoRequestDongThoi, i =>
            GuiAsync(HttpMethod.Post, "/api/v1/check-ins", authLeTan, new WalkInCheckInRequest
            {
                MaKhach = maKhachs[i],
                NgayTraDuKien = DateOnly.FromDateTime(DateTime.Today).AddDays(1),
                Khach = new List<CheckInGuestInfo> { new() { MaPhong = maPhong, SoNguoi = 1 } }
            }));

        Assert.True(ketQua.Count(x => x.Status == HttpStatusCode.Created) == 1, MoTa(ketQua));
        Assert.True(ketQua.Where(x => x.Status != HttpStatusCode.Created).All(x => x.Status == HttpStatusCode.Conflict), MoTa(ketQua));

        var soDangO = await DocCsdlAsync(db => db.ChiTietPhieuNhans.CountAsync(x => x.MaPhong == maPhong && x.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O));
        Assert.Equal(1, soDangO);
    }


    [Fact]
    public async Task CreateBooking_PhongCuoiCung_NRequestDongThoi_KhongOverbooking()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var authLeTan = await DangNhapAsync("letan");
        var (maLoai, maPhongs) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8 BOOK-CONC-01", "8401");
        var homNay = HomNay;

        var maKhachs = new List<string>();
        for (var i = 0; i < SoRequestDongThoi; i++)
            maKhachs.Add(await TaoKhachAsync(authLeTan, $"03980004{i:00}"));

        var tao = await ChayDongThoiAsync(SoRequestDongThoi, i =>
            GuiAsync(HttpMethod.Post, "/api/v1/bookings", authLeTan, new CreateBookingRequest
            {
                LoaiDatPhong = "CA_NHAN",
                MaKhach = maKhachs[i],
                NgayDonDuKien = homNay.AddDays(30),
                NgayTraDuKien = homNay.AddDays(32),
                PhongCanDat = new List<BookingRoomRequest> { new() { MaLoai = maLoai, SoLuong = 1 } }
            }));
        Assert.True(tao.All(x => x.Status == HttpStatusCode.Created), MoTa(tao));
        var maPhieus = tao.Select(x => System.Text.Json.JsonDocument.Parse(x.Body).RootElement.GetProperty("data").GetProperty("maPhieuDat").GetString()!).ToList();

        var coc = await ChayDongThoiAsync(SoRequestDongThoi, i =>
            GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{maPhieus[i]}/confirm-deposit", authLeTan));
        Assert.True(coc.Count(x => x.Status == HttpStatusCode.OK) == 1, MoTa(coc));
        Assert.True(coc.Where(x => x.Status != HttpStatusCode.OK).All(x => x.Body.Contains("ROOM_NOT_AVAILABLE")), MoTa(coc));

        var soDaGiu = await DocCsdlAsync(db => db.ChiTietPhieuDats.CountAsync(x => x.MaPhong == maPhongs[0] && x.PhieuDatPhong.TrangThai == TrangThaiPhieuDat.DA_XAC_NHAN));
        Assert.Equal(1, soDaGiu);
    }

    [Fact]
    public async Task CreateBooking_GiongHetCungKhach_NRequestDongThoi_ChiMotPhieu()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var authLeTan = await DangNhapAsync("letan");
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8 BOOK-DEDUP-01", "8681", "8682", "8683", "8684");
        var maKhach = await TaoKhachAsync(authLeTan, "0398001001");
        var homNay = HomNay;
        CreateBookingRequest Yeu(int ngayDon, int soPhong = 1) => new()
        {
            LoaiDatPhong = soPhong > 1 ? "DOAN" : "CA_NHAN",
            MaKhach = maKhach,
            NgayDonDuKien = homNay.AddDays(ngayDon),
            NgayTraDuKien = homNay.AddDays(ngayDon + 2),
            PhongCanDat = new List<BookingRoomRequest> { new() { MaLoai = maLoai, SoLuong = soPhong } }
        };
        static string MaPhieu((HttpStatusCode Status, string Body) x) => System.Text.Json.JsonDocument.Parse(x.Body).RootElement.GetProperty("data").GetProperty("maPhieuDat").GetString()!;
        async Task<(HttpStatusCode Status, string Body)> GuiTrongAsync(CreateBookingRequest r)
        {
            var res = await GuiAsync(HttpMethod.Post, "/api/v1/bookings", authLeTan, r);
            return (res.StatusCode, await res.Content.ReadAsStringAsync());
        }
        Task<int> DemPhieu() => DocCsdlAsync(db => db.PhieuDatPhongs.CountAsync(x => x.MaKhach == maKhach));

        var ketQua = await ChayDongThoiAsync(SoRequestDongThoi, _ => GuiAsync(HttpMethod.Post, "/api/v1/bookings", authLeTan, Yeu(50)));
        Assert.True(ketQua.All(x => x.Status == HttpStatusCode.Created), MoTa(ketQua));
        Assert.Single(ketQua.Select(MaPhieu).Distinct());
        Assert.Equal(1, await DemPhieu());

        var lai = await GuiTrongAsync(Yeu(50));
        Assert.Equal(MaPhieu(ketQua[0]), MaPhieu(lai));
        Assert.Equal(1, await DemPhieu());

        var khacNgay = await GuiTrongAsync(Yeu(55));
        var khacSoPhong = await GuiTrongAsync(Yeu(50, soPhong: 2));
        Assert.NotEqual(MaPhieu(ketQua[0]), MaPhieu(khacNgay));
        Assert.NotEqual(MaPhieu(ketQua[0]), MaPhieu(khacSoPhong));
        Assert.Equal(3, await DemPhieu());

        await DocCsdlAsync(db => db.PhieuDatPhongs.Where(x => x.MaKhach == maKhach).ExecuteUpdateAsync(s => s.SetProperty(x => x.NgayDat, DateTime.Now.AddSeconds(-(BookingService.CuaSoChongGuiTrungGiay + 20)))));
        var sau = await GuiTrongAsync(Yeu(50));
        Assert.Equal(HttpStatusCode.Created, sau.Status);
        Assert.NotEqual(MaPhieu(ketQua[0]), MaPhieu(sau));
        Assert.Equal(4, await DemPhieu());
    }

    [Fact]
    public async Task CreateBooking_KhuyenMaiConMotLuot_NRequestDongThoi_KhongVuotGioiHan()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var authLeTan = await DangNhapAsync("letan");
        var tenPhongs = Enumerable.Range(1, SoRequestDongThoi).Select(i => $"85{i:00}").ToArray();
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8 PROMO-CONC-01", tenPhongs);
        var homNay = HomNay;

        var km = await DocDataAsync<PromotionDto>(await GuiAsync(HttpMethod.Post, "/api/v1/promotions", authQuanLy, new PromotionRequest
        {
            TenKM = "K8 khuyến mãi 1 lượt",
            LoaiKM = "SO_TIEN_CO_DINH",
            GiaTri = 50_000m,
            NgayBatDau = homNay,
            NgayKetThuc = homNay.AddDays(1),
            SoLuongGioiHan = 1
        }), HttpStatusCode.Created);

        var maKhachs = new List<string>();
        for (var i = 0; i < SoRequestDongThoi; i++)
            maKhachs.Add(await TaoKhachAsync(authLeTan, $"03980005{i:00}"));

        var ketQua = await ChayDongThoiAsync(SoRequestDongThoi, i =>
            GuiAsync(HttpMethod.Post, "/api/v1/bookings", authLeTan, new CreateBookingRequest
            {
                LoaiDatPhong = "CA_NHAN",
                MaKhach = maKhachs[i],
                NgayDonDuKien = homNay.AddDays(40),
                NgayTraDuKien = homNay.AddDays(41),
                PhongCanDat = new List<BookingRoomRequest> { new() { MaLoai = maLoai, SoLuong = 1 } },
                MaKhuyenMai = km.MaKM
            }));

        Assert.True(ketQua.Count(x => x.Status == HttpStatusCode.Created) == 1, MoTa(ketQua));
        Assert.True(ketQua.Where(x => x.Status != HttpStatusCode.Created).All(x => x.Body.Contains("KHUYEN_MAI_HET_LUOT")), MoTa(ketQua));

        var (daDung, soApDung) = await DocCsdlAsync(async db => (
            await db.KhuyenMais.Where(x => x.MaKM == km.MaKM).Select(x => x.SoLuongDaSuDung).SingleAsync(),
            await db.ChiTietKhuyenMais.CountAsync(x => x.MaKM == km.MaKM)));
        Assert.Equal(1, daDung);
        Assert.Equal(1, soApDung);
    }


    [Fact]
    public async Task CreateGuest_NRequestHopLeDongThoi_TatCaThanhCong_MaKhongTrung()
    {
        var authLeTan = await DangNhapAsync("letan");

        var ketQua = await ChayDongThoiAsync(SoRequestDongThoi, i =>
            GuiAsync(HttpMethod.Post, "/api/v1/guests", authLeTan, new GuestRequest { HoTen = $"Khách đồng thời {i}", SoDT = $"03980006{i:00}" }));

        Assert.True(ketQua.All(x => x.Status == HttpStatusCode.Created), MoTa(ketQua));
    }

    [Fact]
    public async Task CreateGuest_CungSoDT_NRequestDongThoi_ChiMotKhachDuocTao()
    {
        var authLeTan = await DangNhapAsync("letan");
        const string soDT = "0398000999";

        var ketQua = await ChayDongThoiAsync(SoRequestDongThoi, i =>
            GuiAsync(HttpMethod.Post, "/api/v1/guests", authLeTan, new GuestRequest { HoTen = $"Khách trùng SĐT {i}", SoDT = soDT }));

        Assert.True(ketQua.Count(x => x.Status == HttpStatusCode.Created) == 1, MoTa(ketQua));
        Assert.True(ketQua.Where(x => x.Status != HttpStatusCode.Created).All(x => x.Body.Contains("SDT_DA_TON_TAI")), MoTa(ketQua));

        var soKhach = await DocCsdlAsync(db => db.Khachs.CountAsync(x => x.SoDT == soDT));
        Assert.Equal(1, soKhach);
    }

    [Fact]
    public async Task WalkIn_NPhongKhacNhauDongThoi_TatCaThanhCong_MaPhieuNhanKhongTrung()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var authLeTan = await DangNhapAsync("letan");
        var tenPhongs = Enumerable.Range(1, SoRequestDongThoi).Select(i => $"86{i:00}").ToArray();
        var (_, maPhongs) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8 CODEGEN-CONC-02", tenPhongs);

        var maKhachs = new List<string>();
        for (var i = 0; i < SoRequestDongThoi; i++)
            maKhachs.Add(await TaoKhachAsync(authLeTan, $"03980007{i:00}"));

        var ketQua = await ChayDongThoiAsync(SoRequestDongThoi, i =>
            GuiAsync(HttpMethod.Post, "/api/v1/check-ins", authLeTan, new WalkInCheckInRequest
            {
                MaKhach = maKhachs[i],
                NgayTraDuKien = DateOnly.FromDateTime(DateTime.Today).AddDays(1),
                Khach = new List<CheckInGuestInfo> { new() { MaPhong = maPhongs[i], SoNguoi = 1 } }
            }));

        Assert.True(ketQua.All(x => x.Status == HttpStatusCode.Created), MoTa(ketQua));
    }

    [Fact]
    public async Task CreateBooking_NLoaiPhongKhacNhauCungNgayDon_TatCaThanhCong_MaPhieuDatKhongTrung()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var authLeTan = await DangNhapAsync("letan");
        var homNay = HomNay;

        var maLoais = new List<string>();
        var maKhachs = new List<string>();
        for (var i = 0; i < SoRequestDongThoi; i++)
        {
            maLoais.Add((await TaoLoaiPhongRiengAsync(authQuanLy, $"K8 CODEGEN-CONC-03 {i}", $"87{i:00}")).MaLoai);
            maKhachs.Add(await TaoKhachAsync(authLeTan, $"03980008{i:00}"));
        }

        var ketQua = await ChayDongThoiAsync(SoRequestDongThoi, i =>
            GuiAsync(HttpMethod.Post, "/api/v1/bookings", authLeTan, new CreateBookingRequest
            {
                LoaiDatPhong = "CA_NHAN",
                MaKhach = maKhachs[i],
                NgayDonDuKien = homNay.AddDays(50),
                NgayTraDuKien = homNay.AddDays(51),
                PhongCanDat = new List<BookingRoomRequest> { new() { MaLoai = maLoais[i], SoLuong = 1 } }
            }));

        Assert.True(ketQua.All(x => x.Status == HttpStatusCode.Created), MoTa(ketQua));
    }
}
