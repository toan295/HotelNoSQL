using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Guests;
using HotelNoSQL.Api.DTOs.Rooms;
using HotelNoSQL.Api.DTOs.RoomTypes;
using HotelNoSQL.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

public abstract class SystemTestBase
{
    protected static readonly JsonSerializerOptions JsonWeb = new(JsonSerializerDefaults.Web);

    protected readonly IntegrationTestFixture Fixture;
    protected readonly HttpClient Client;

    protected SystemTestBase(IntegrationTestFixture fixture)
    {
        Fixture = fixture;
        Client = fixture.Client;
    }

    protected static DateOnly HomNay => DateOnly.FromDateTime(DateTime.Now);

    protected async Task<AuthenticationHeaderValue> DangNhapAsync(string tenDangNhap, string matKhau = "Demo@123")
    {
        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest { TenDangNhap = tenDangNhap, MatKhau = matKhau });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResultDto>>();
        return new AuthenticationHeaderValue("Bearer", body!.Data!.AccessToken);
    }

    protected async Task<HttpResponseMessage> GuiAsync(HttpMethod method, string url, AuthenticationHeaderValue auth, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null) request.Content = JsonContent.Create(body);
        request.Headers.Authorization = auth;
        return await Client.SendAsync(request);
    }

    protected static async Task<T> DocDataAsync<T>(HttpResponseMessage response, HttpStatusCode mongDoi)
    {
        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == mongDoi, $"Mong đợi {(int)mongDoi}, nhận {(int)response.StatusCode}: {raw}");
        return JsonSerializer.Deserialize<ApiResponse<T>>(raw, JsonWeb)!.Data!;
    }

    protected static async Task<ApiErrorResponse> DocLoiAsync(HttpResponseMessage response, HttpStatusCode mongDoi, string maLoi)
    {
        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == mongDoi, $"Mong đợi {(int)mongDoi} {maLoi}, nhận {(int)response.StatusCode}: {raw}");
        var body = JsonSerializer.Deserialize<ApiErrorResponse>(raw, JsonWeb)!;
        Assert.Equal(maLoi, body.Error.Code);
        return body;
    }

    protected async Task<(string MaLoai, List<string> MaPhong)> TaoLoaiPhongRiengAsync(AuthenticationHeaderValue authQuanLy, string tenLoai, params string[] tenPhongs)
    {
        var loai = await DocDataAsync<RoomTypeDto>(await GuiAsync(HttpMethod.Post, "/api/v1/room-types", authQuanLy,
            new RoomTypeRequest { TenLoai = tenLoai, SoNguoiTieuChuan = 2, DonGia = 500_000m, PhuThu = 100_000m }), HttpStatusCode.Created);

        var maPhongs = new List<string>();
        foreach (var ten in tenPhongs)
            maPhongs.Add(await TaoPhongAsync(authQuanLy, ten, loai.MaLoai));
        return (loai.MaLoai, maPhongs);
    }

    protected async Task<string> TaoPhongAsync(AuthenticationHeaderValue authQuanLy, string tenPhong, string maLoai, string? tinhTrang = null)
    {
        var phong = await DocDataAsync<RoomDto>(await GuiAsync(HttpMethod.Post, "/api/v1/rooms", authQuanLy,
            new RoomRequest { TenPhong = tenPhong, Tang = 7, MaLoai = maLoai, TinhTrang = tinhTrang }), HttpStatusCode.Created);
        return phong.MaPhong;
    }

    protected async Task<string> TaoKhachAsync(AuthenticationHeaderValue authLeTan, string soDT)
    {
        var khach = await DocDataAsync<GuestDto>(await GuiAsync(HttpMethod.Post, "/api/v1/guests", authLeTan,
            new GuestRequest { HoTen = $"Khách Khối 8 {soDT}", SoDT = soDT, CCCD = "0792" + soDT[2..] }), HttpStatusCode.Created);
        return khach.MaKhach;
    }

    protected async Task<BookingDto> TaoPhieuDatAsync(AuthenticationHeaderValue authLeTan, string maKhach, string maLoai, int soPhong,
        DateOnly ngayDon, DateOnly ngayTra, string? maKhuyenMai = null)
    {
        return await DocDataAsync<BookingDto>(await GuiAsync(HttpMethod.Post, "/api/v1/bookings", authLeTan, new CreateBookingRequest
        {
            LoaiDatPhong = soPhong > 1 ? "DOAN" : "CA_NHAN",
            MaKhach = maKhach,
            NgayDonDuKien = ngayDon,
            NgayTraDuKien = ngayTra,
            PhongCanDat = new List<BookingRoomRequest> { new() { MaLoai = maLoai, SoLuong = soPhong } },
            MaKhuyenMai = maKhuyenMai
        }), HttpStatusCode.Created);
    }

    protected async Task<BookingDto> XacNhanCocAsync(AuthenticationHeaderValue authLeTan, string maPhieuDat)
        => await DocDataAsync<BookingDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{maPhieuDat}/confirm-deposit", authLeTan), HttpStatusCode.OK);

    protected async Task<BookingDto> TaoPhieuDatDaXacNhanAsync(AuthenticationHeaderValue authLeTan, string maKhach, string maLoai, int soPhong, string? maKhuyenMai = null)
    {
        var phieu = await TaoPhieuDatAsync(authLeTan, maKhach, maLoai, soPhong, HomNay, HomNay.AddDays(1), maKhuyenMai);
        return await XacNhanCocAsync(authLeTan, phieu.MaPhieuDat);
    }

    protected static BookingCheckInRequest YeuCauNhanPhong(int soNguoi, params string[] maPhongs) => new()
    {
        PhongNhan = maPhongs.ToList(),
        Khach = maPhongs.Select(p => new CheckInGuestInfo { MaPhong = p, SoNguoi = soNguoi }).ToList()
    };

    protected async Task<CheckInResultDto> NhanPhongWalkInAsync(AuthenticationHeaderValue authLeTan, string maKhach, string maPhong, int soNguoi)
        => await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, "/api/v1/check-ins", authLeTan, new WalkInCheckInRequest
        {
            MaKhach = maKhach,
            NgayTraDuKien = HomNay.AddDays(1),
            Khach = new List<CheckInGuestInfo> { new() { MaPhong = maPhong, SoNguoi = soNguoi } }
        }), HttpStatusCode.Created);

    protected static async Task<List<(HttpStatusCode Status, string Body)>> ChayDongThoiAsync(int soLuong, Func<int, Task<HttpResponseMessage>> guiRequest)
    {
        var cong = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, soLuong).Select(i => Task.Run(async () =>
        {
            await cong.Task;
            var response = await guiRequest(i);
            return (response.StatusCode, await response.Content.ReadAsStringAsync());
        })).ToList();

        await Task.Delay(50);
        cong.SetResult();
        return (await Task.WhenAll(tasks)).ToList();
    }

    protected static string MoTa(List<(HttpStatusCode Status, string Body)> ketQua) =>
        string.Join(Environment.NewLine, ketQua.Select(x => $"{(int)x.Status}: {x.Body}"));

    protected Task<int> PhongTrongNgayAsync(DateOnly d)
        => DocCsdlAsync(db => db.Phongs.CountAsync(p => p.NgayTao == null || p.NgayTao < d.AddDays(1).ToDateTime(TimeOnly.MinValue)));

    protected async Task<int> KhaDungAsync(DateOnly tu, DateOnly den)
    {
        var tong = 0;
        for (var d = tu; d <= den; d = d.AddDays(1)) tong += await PhongTrongNgayAsync(d);
        return tong;
    }

    protected async Task<T> DocCsdlAsync<T>(Func<HotelNoSQLDbContext, Task<T>> truyVan)
    {
        using var scope = Fixture.Factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<HotelNoSQLDbContext>();
        return await truyVan(context);
    }

    protected Task<List<RoomStatusHistoryDto>> LichSuPhongAsync(string maPhong) => DocCsdlAsync(async db =>
    {
        var dong = await db.LichSuTinhTrangPhongs.AsNoTracking().Where(x => x.MaPhong == maPhong)
            .OrderByDescending(x => x.ThoiGian).ThenByDescending(x => x.MaLichSu).ToListAsync();
        var tenDN = dong.Where(x => x.MaTaiKhoan != null).Select(x => x.MaTaiKhoan!).Distinct().ToList();
        var hoTen = await db.TaiKhoans.AsNoTracking().Where(x => tenDN.Contains(x.TenDN))
            .Select(x => new { x.TenDN, HoTen = x.NhanVien != null ? x.NhanVien.HoTen : null }).ToDictionaryAsync(x => x.TenDN, x => x.HoTen);
        return dong.Select(x => new RoomStatusHistoryDto
        {
            MaLichSu = x.MaLichSu, MaPhong = x.MaPhong, TuTinhTrang = x.TuTinhTrang.ToString(), DenTinhTrang = x.DenTinhTrang.ToString(), ThoiGian = x.ThoiGian,
            MaTaiKhoan = x.MaTaiKhoan, HoTenNguoiThucHien = x.MaTaiKhoan is null ? null : hoTen.GetValueOrDefault(x.MaTaiKhoan), LyDo = x.LyDo
        }).ToList();
    });

    protected Task<List<AuditLogDto>> LichSuPhieuAsync(string maPhieuDat)
        => DocCsdlAsync(db => NhatKyTruyVan.LocAsync(db, "q=" + maPhieuDat));
}

public class RoomStatusHistoryDto
{
    public long MaLichSu { get; set; }
    public string MaPhong { get; set; } = null!;
    public string TuTinhTrang { get; set; } = null!;
    public string DenTinhTrang { get; set; } = null!;
    public DateTime ThoiGian { get; set; }
    public string? MaTaiKhoan { get; set; }
    public string? HoTenNguoiThucHien { get; set; }
    public string? LyDo { get; set; }
}
