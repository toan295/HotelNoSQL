using System.Net;
using System.Net.Http.Headers;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

public abstract class ReceptionistDeep2Base : ManagerDeepBase
{
    protected AuthenticationHeaderValue AuthLeTan2 = null!;

    protected ReceptionistDeep2Base(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    protected async Task DangNhap2Async()
    {
        await DangNhapCacVaiTroAsync();
        AuthLeTan2 = await DangNhapAsync("letan2");
    }

    protected async Task<(AuthenticationHeaderValue Auth, string MaKhach)> KhachWebAsync(string soDT)
    {
        await TaoKhachDangNhapAsync(soDT);
        var auth = await DangNhapAsync(soDT, "KhachDeep@2026");
        var maKhach = await DocCsdlAsync(db => db.TaiKhoans.Where(x => x.TenDN == soDT).Select(x => x.MaKhach!).FirstAsync());
        return (auth, maKhach);
    }


    protected Task<string> TinhTrangAsync(string maPhong)
        => DocCsdlAsync(db => db.Phongs.Where(x => x.MaPhong == maPhong).Select(x => x.TinhTrang.ToString()).FirstAsync());

    protected Task DatTinhTrangAsync(string maPhong, TinhTrangPhong tt)
        => SuaCsdlAsync(async db => await db.Phongs.Where(x => x.MaPhong == maPhong).ExecuteUpdateAsync(s => s.SetProperty(x => x.TinhTrang, tt)));

    protected Task<string> TrangThaiPhieuAsync(string maPhieuDat)
        => DocCsdlAsync(db => db.PhieuDatPhongs.Where(x => x.MaPhieuDat == maPhieuDat).Select(x => x.TrangThai.ToString()).FirstAsync());

    protected Task<int> DemPhieuNhanAsync(string maPhieuDat)
        => DocCsdlAsync(db => db.PhieuNhanPhongs.CountAsync(x => x.MaPhieuDat == maPhieuDat));

    protected Task<int> DemPhieuNhanCuaKhachAsync(string maKhach)
        => DocCsdlAsync(db => db.PhieuNhanPhongs.CountAsync(x => x.MaKhach == maKhach));

    protected Task<int> DemHoaDonAsync(string maPhieuNhan)
        => DocCsdlAsync(db => db.HoaDons.CountAsync(x => x.MaPhieuNhan == maPhieuNhan));

    protected Task<int> DemDongDichVuAsync(string maPhieuNhan)
        => DocCsdlAsync(db => db.ChiTietSuDungDVs.CountAsync(x => x.MaPhieuNhan == maPhieuNhan));

    protected Task<int> DemLuotDangOAsync(string maPhong)
        => DocCsdlAsync(db => db.ChiTietPhieuNhans.CountAsync(x => x.MaPhong == maPhong && x.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O));

    protected Task<int> DemKhachAsync()
        => DocCsdlAsync(db => db.Khachs.CountAsync());

    protected Task<int> DemNhatKyAsync(string hanhDong, string doiTuong)
        => DocCsdlAsync(db => db.NhatKyThaoTacs.CountAsync(x => x.HanhDong == hanhDong && x.DoiTuongTacDong == doiTuong));


    protected static string UrlNhan(string maPhieuDat) => $"/api/v1/bookings/{maPhieuDat}/check-in";
    protected static string UrlLuot(string pn, string phong) => $"/api/v1/stays/{pn}/{phong}";

    protected async Task<string> TaoKhachKhongCccdAsync(string soDT, string? hoTen = null)
    {
        var khach = await DocDataAsync<HotelNoSQL.Api.DTOs.Guests.GuestDto>(await GuiAsync(HttpMethod.Post, "/api/v1/guests", AuthLeTan,
            new HotelNoSQL.Api.DTOs.Guests.GuestRequest { HoTen = hoTen ?? $"Khách LT {soDT}", SoDT = soDT }), HttpStatusCode.Created);
        return khach.MaKhach;
    }

    protected async Task<BookingDto> PhieuCocAsync(string maKhach, string maLoai, int soPhong, int don, int tra)
    {
        var p = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, soPhong, HomNay.AddDays(don), HomNay.AddDays(tra));
        return await XacNhanCocAsync(AuthLeTan, p.MaPhieuDat);
    }

    protected async Task<(string MaKhach, string MaPhieuNhan)> VangLaiNhanAsync(string maPhong, string soDT, int soNguoi = 1, int soDem = 1)
    {
        var maKhach = await TaoKhachAsync(AuthLeTan, soDT);
        var nhan = await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, "/api/v1/check-ins", AuthLeTan, new WalkInCheckInRequest
        {
            MaKhach = maKhach,
            NgayTraDuKien = HomNay.AddDays(soDem),
            Khach = new List<CheckInGuestInfo> { new() { MaPhong = maPhong, SoNguoi = soNguoi } }
        }), HttpStatusCode.Created);
        return (maKhach, nhan.MaPhieuNhan);
    }

    protected async Task<CheckInResultDto> NhanTheoPhieuAsync(string maPhieuDat, int soNguoi, params string[] phongs)
        => await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, UrlNhan(maPhieuDat), AuthLeTan, YeuCauNhanPhong(soNguoi, phongs)), HttpStatusCode.Created);

    protected async Task<FolioDto> FolioAsync(string pn, string phong, AuthenticationHeaderValue? auth = null)
        => await DocDataAsync<FolioDto>(await GuiAsync(HttpMethod.Get, $"{UrlLuot(pn, phong)}/folio", auth ?? AuthLeTan), HttpStatusCode.OK);

    protected async Task<CheckOutResultDto> TraPhongAsync(string pn, string phong, object? body = null)
        => await DocDataAsync<CheckOutResultDto>(await GuiAsync(HttpMethod.Post, $"{UrlLuot(pn, phong)}/check-out", AuthLeTan, body ?? new { }), HttpStatusCode.OK);

    protected async Task<CheckOutInfoDto> InfoTraAsync(string pn, string phong, bool treGio = false)
        => await LayAsync<CheckOutInfoDto>($"{UrlLuot(pn, phong)}/check-out-info?apDungPhuThuTreGio={(treGio ? "true" : "false")}", AuthLeTan);

    protected Task LuiNgayNhanAsync(string maPhieuNhan, int soNgay)
        => SuaCsdlAsync(async db => await db.ChiTietPhieuNhans.Where(x => x.MaPhieuNhan == maPhieuNhan)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.NgayNhan, x => x.NgayNhan.AddDays(-soNgay))));

    protected async Task<(string MaLoai, List<string> MaPhong)> TaoLoaiTuyChinhAsync(string ten, int tieuChuan, decimal donGia, decimal phuThu, params string[] tenPhongs)
    {
        var loai = await DocDataAsync<HotelNoSQL.Api.DTOs.RoomTypes.RoomTypeDto>(await GuiAsync(HttpMethod.Post, "/api/v1/room-types", AuthQuanLy,
            new { tenLoai = ten, soNguoiTieuChuan = tieuChuan, donGia, phuThu }), HttpStatusCode.Created);
        var phongs = new List<string>();
        foreach (var t in tenPhongs) phongs.Add(await TaoPhongAsync(AuthQuanLy, t, loai.MaLoai));
        return (loai.MaLoai, phongs);
    }

    protected async Task<string> TaoDichVuAsync(string ten, decimal gia, string donVi = "lần")
        => (await DocDataAsync<HotelNoSQL.Api.DTOs.Services.ServiceDto>(await GuiAsync(HttpMethod.Post, "/api/v1/services", AuthQuanLy,
            new HotelNoSQL.Api.DTOs.Services.ServiceRequest { TenDV = ten, GiaDV = gia, DonViTinh = donVi }), HttpStatusCode.Created)).MaDV;

    protected Task<KetQua> SuaDichVuAsync(string maDV, string ten, decimal gia, string donVi = "lần", bool? hoatDong = null)
        => ThuAsync(HttpMethod.Put, $"/api/v1/services/{maDV}", AuthQuanLy, new HotelNoSQL.Api.DTOs.Services.ServiceRequest { TenDV = ten, GiaDV = gia, DonViTinh = donVi, HoatDong = hoatDong });


    protected async Task<string> AnhChupAsync(string? maPhieuDat, params string[] phongs)
    {
        var trangThai = maPhieuDat is null ? "-" : await TrangThaiPhieuAsync(maPhieuDat);
        var soNhan = maPhieuDat is null ? 0 : await DemPhieuNhanAsync(maPhieuDat);
        var ds = new List<string>();
        foreach (var p in phongs.OrderBy(x => x, StringComparer.Ordinal)) ds.Add($"{p}={await TinhTrangAsync(p)}/{await DemLuotDangOAsync(p)}");
        return $"{trangThai}|nhan={soNhan}|{string.Join(",", ds)}";
    }
}
