using System.Net;
using System.Net.Http.Json;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Payments;
using HotelNoSQL.Api.DTOs.Promotions;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerBookingEditTests : ManagerTestBase
{
    public ManagerBookingEditTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private Task<HttpResponseMessage> SuaAsync(System.Net.Http.Headers.AuthenticationHeaderValue auth, string maPhieu, DateOnly don, DateOnly tra, string? lyDo = "Khách đổi lịch bay")
        => GuiAsync(HttpMethod.Put, $"/api/v1/bookings/{maPhieu}", auth, new UpdateBookingRequest { NgayDonDuKien = don, NgayTraDuKien = tra, LyDo = lyDo });

    [Fact]
    public async Task SuaNgay_PhieuChoXacNhanCoc_TinhLaiGiaVaCoc_HuyQrCu_GhiNhatKy()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("MGR Sửa chờ cọc", 500_000m, "9201");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0397002001");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(20), HomNay.AddDays(22));
        Assert.Equal(500_000m, phieu.TienCoc);

        var qr = await DocDataAsync<TransferDto>(await GuiAsync(HttpMethod.Post, "/api/v1/payments/transfers", AuthLeTan,
            new CreateTransferRequest { LoaiThamChieu = "DAT_COC", MaThamChieu = phieu.MaPhieuDat }), HttpStatusCode.Created);

        var sau = await DocDataAsync<BookingDto>(await SuaAsync(AuthQuanLy, phieu.MaPhieuDat, HomNay.AddDays(25), HomNay.AddDays(28)), HttpStatusCode.OK);
        Assert.Equal(HomNay.AddDays(25), sau.NgayDonDuKien);
        Assert.Equal(HomNay.AddDays(28), sau.NgayTraDuKien);
        Assert.Equal("CHO_XAC_NHAN", sau.TrangThai);
        Assert.Equal(1_500_000m, sau.TongTienDuKien);
        Assert.Equal(750_000m, sau.TienCoc);
        Assert.Equal(500_000m, Assert.Single(sau.PhongDaGiu).DonGiaApDung);

        var trangThaiQr = await DocCsdlAsync(db => db.GiaoDichChuyenKhoans.Where(x => x.MaGiaoDich == qr.MaGiaoDich).Select(x => x.TrangThai).SingleAsync());
        Assert.Equal(TrangThaiGiaoDichChuyenKhoan.DA_HUY, trangThaiQr);

        var lichSu = await LichSuPhieuAsync(phieu.MaPhieuDat);
        var dong = Assert.Single(lichSu, x => x.HanhDong == "SUA_DAT_PHONG");
        Assert.Equal("quanly", dong.TaiKhoan);
        Assert.Equal("DAT_PHONG", dong.Nhom);
        Assert.Equal("Sửa phiếu đặt phòng (đổi ngày / phòng / loại phòng)", dong.MoTaHanhDong);
        Assert.Contains($"ngayCu={HomNay.AddDays(20):yyyy-MM-dd}..{HomNay.AddDays(22):yyyy-MM-dd}", dong.ChiTiet);
        Assert.Contains($"ngayMoi={HomNay.AddDays(25):yyyy-MM-dd}..{HomNay.AddDays(28):yyyy-MM-dd}", dong.ChiTiet);
        Assert.Contains("tongCu=1000000; tongMoi=1500000", dong.ChiTiet);
        Assert.Contains("tienCoc=500000->750000", dong.ChiTiet);
        Assert.Contains("lyDo=Khách đổi lịch bay", dong.ChiTiet);

        Assert.Contains(await TimPhieuAsync($"q={phieu.MaPhieuDat}"), x => x.NgayDonDuKien == HomNay.AddDays(25));
    }

    [Fact]
    public async Task SuaNgay_PhieuDaThuCoc_GiuNguyenSoCocDaThu_KhuyenMaiTinhLaiTheoTongMoi()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("MGR Sửa đã cọc", 400_000m, "9202");
        var km = await DocDataAsync<PromotionDto>(await GuiAsync(HttpMethod.Post, "/api/v1/promotions", AuthQuanLy, new PromotionRequest
        {
            TenKM = "MGR Sửa KM 10%", LoaiKM = "PHAN_TRAM", GiaTri = 10, PhanTramKM = 10, NgayBatDau = HomNay, NgayKetThuc = HomNay.AddDays(365)
        }), HttpStatusCode.Created);
        var maKhach = await TaoKhachAsync(AuthLeTan, "0397002002");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(30), HomNay.AddDays(32), km.MaKM);
        Assert.Equal(80_000m, phieu.TongKhuyenMai);
        phieu = await XacNhanCocAsync(AuthLeTan, phieu.MaPhieuDat);

        var sau = await DocDataAsync<BookingDto>(await SuaAsync(AuthQuanLy, phieu.MaPhieuDat, HomNay.AddDays(30), HomNay.AddDays(34)), HttpStatusCode.OK);
        Assert.Equal("DA_XAC_NHAN", sau.TrangThai);
        Assert.Equal(1_600_000m, sau.TongTienDuKien);
        Assert.Equal(400_000m, sau.TienCoc);
        Assert.Equal(160_000m, sau.TongKhuyenMai);

        var ngan = await DocDataAsync<BookingDto>(await SuaAsync(AuthQuanLy, phieu.MaPhieuDat, HomNay.AddDays(31), HomNay.AddDays(32), "Rút ngắn"), HttpStatusCode.OK);
        Assert.Equal(400_000m, ngan.TongTienDuKien);
        Assert.Equal(40_000m, ngan.TongKhuyenMai);
        Assert.Equal(400_000m, ngan.TienCoc);
        Assert.Equal(2, (await NhatKyAsync($"q={phieu.MaPhieuDat}")).Count(x => x.HanhDong == "SUA_DAT_PHONG"));
    }

    [Fact]
    public async Task SuaNgay_PhongKhongTrongKhoangMoi_BiChan_NhungDichChuyenTrongChinhKhoangCuThiDuoc()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("MGR Sửa xung đột", 500_000m, "9205");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0397002004");
        var a = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(60), HomNay.AddDays(62));
        var b = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(64), HomNay.AddDays(66));
        await XacNhanCocAsync(AuthLeTan, a.MaPhieuDat);

        var loi = await DocLoiAsync(await SuaAsync(AuthQuanLy, b.MaPhieuDat, HomNay.AddDays(61), HomNay.AddDays(63)), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        Assert.Contains("9205", loi.Error.Message);
        Assert.Equal(HomNay.AddDays(64), (await LayAsync<BookingDto>($"/api/v1/bookings/{b.MaPhieuDat}", AuthQuanLy)).NgayDonDuKien);

        var ok = await DocDataAsync<BookingDto>(await SuaAsync(AuthQuanLy, b.MaPhieuDat, HomNay.AddDays(62), HomNay.AddDays(65)), HttpStatusCode.OK);
        Assert.Equal(HomNay.AddDays(62), ok.NgayDonDuKien);

        var dich = await DocDataAsync<BookingDto>(await SuaAsync(AuthQuanLy, b.MaPhieuDat, HomNay.AddDays(63), HomNay.AddDays(66)), HttpStatusCode.OK);
        Assert.Equal(HomNay.AddDays(63), dich.NgayDonDuKien);

        var c = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(62), HomNay.AddDays(63));
        Assert.Equal(HomNay.AddDays(62), c.NgayDonDuKien);
    }

}
