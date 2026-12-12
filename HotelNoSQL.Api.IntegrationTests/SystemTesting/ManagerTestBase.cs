using System.Net;
using System.Net.Http.Headers;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Rooms;
using HotelNoSQL.Api.DTOs.RoomTypes;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

public abstract class ManagerTestBase : SystemTestBase
{
    protected AuthenticationHeaderValue AuthQuanLy = null!;
    protected AuthenticationHeaderValue AuthLeTan = null!;
    protected AuthenticationHeaderValue AuthKeToan = null!;
    protected AuthenticationHeaderValue AuthBuongPhong => AuthLeTan;
    protected AuthenticationHeaderValue AuthBuongPhong2 => AuthLeTan;

    protected ManagerTestBase(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    protected async Task DangNhapCacVaiTroAsync()
    {
        AuthQuanLy = await DangNhapAsync("quanly");
        AuthLeTan = await DangNhapAsync("letan");
        AuthKeToan = await DangNhapAsync("letan");
    }

    protected async Task<HttpStatusCode> StatusAsync(HttpMethod method, string url, AuthenticationHeaderValue auth, object? body = null)
        => (await GuiAsync(method, url, auth, body)).StatusCode;

    protected async Task<T> LayAsync<T>(string url, AuthenticationHeaderValue auth)
        => await DocDataAsync<T>(await GuiAsync(HttpMethod.Get, url, auth), HttpStatusCode.OK);

    protected async Task<(string MaLoai, List<string> MaPhong)> TaoLoaiPhongGiaAsync(string tenLoai, decimal donGia, params string[] tenPhongs)
    {
        var loai = await DocDataAsync<RoomTypeDto>(await GuiAsync(HttpMethod.Post, "/api/v1/room-types", AuthQuanLy,
            new RoomTypeRequest { TenLoai = tenLoai, SoNguoiTieuChuan = 2, DonGia = donGia, PhuThu = 100_000m }), HttpStatusCode.Created);
        var phongs = new List<string>();
        foreach (var ten in tenPhongs)
            phongs.Add(await TaoPhongAsync(AuthQuanLy, ten, loai.MaLoai));
        return (loai.MaLoai, phongs);
    }

    protected async Task<(string MaPhieuNhan, string MaPhong, string MaHD, InvoiceDto HoaDon)> TaoHoaDonConNoAsync(string maPhong, string soDT)
    {
        var maKhach = await TaoKhachAsync(AuthLeTan, soDT);
        var nhan = await NhanPhongWalkInAsync(AuthLeTan, maKhach, maPhong, 1);
        var tra = await DocDataAsync<CheckOutResultDto>(await GuiAsync(HttpMethod.Post,
            $"/api/v1/stays/{nhan.MaPhieuNhan}/{maPhong}/check-out", AuthLeTan, new { }), HttpStatusCode.OK);
        var hoaDon = await LayAsync<InvoiceDto>($"/api/v1/invoices/{tra.MaHoaDon}", AuthLeTan);
        return (nhan.MaPhieuNhan, maPhong, tra.MaHoaDon!, hoaDon);
    }

    protected async Task<InvoiceDto> ThuTienMatAsync(string maHD, decimal soTien)
        => await DocDataAsync<InvoiceDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/invoices/{maHD}/payments", AuthKeToan,
            new PaymentRequest { HinhThucThanhToan = "TIEN_MAT", SoTien = soTien }), HttpStatusCode.Created);

    protected Task<List<AuditLogDto>> NhatKyAsync(string query)
        => DocCsdlAsync(db => NhatKyTruyVan.LocAsync(db, query));

    protected async Task<List<BookingSummaryDto>> TimPhieuAsync(string query)
        => await LayAsync<List<BookingSummaryDto>>($"/api/v1/bookings?pageSize=100&{query}", AuthQuanLy);

    protected async Task<RoomDto> LayPhongAsync(string maPhong)
        => (await LayAsync<List<RoomDto>>("/api/v1/rooms", AuthQuanLy)).Single(x => x.MaPhong == maPhong);

    protected Task SuaCsdlAsync(Func<HotelNoSQLDbContext, Task> sua)
        => DocCsdlAsync(async db => { await sua(db); await db.SaveChangesAsync(); return 0; });

    protected Task LuiNgayPhieuAsync(string maPhieuDat, int soNgay)
        => DocCsdlAsync(async db =>
        {
            await db.PhieuDatPhongs.Where(x => x.MaPhieuDat == maPhieuDat).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.NgayDonDuKien, x => x.NgayDonDuKien.AddDays(-soNgay))
                .SetProperty(x => x.NgayTraDuKien, x => x.NgayTraDuKien.AddDays(-soNgay)));
            await db.ChiTietPhieuNhans.Where(x => x.PhieuNhanPhong.MaPhieuDat == maPhieuDat && x.NgayTraDuKien != null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.NgayTraDuKien, x => x.NgayTraDuKien!.Value.AddDays(-soNgay)));
            return 0;
        });
}
