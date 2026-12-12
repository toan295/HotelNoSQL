using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Rooms;
using HotelNoSQL.Api.DTOs.RoomTypes;
using HotelNoSQL.Api.DTOs.Stays;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerDeepRoomTypeTests : ManagerDeepBase
{
    public ManagerDeepRoomTypeTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string U = "/api/v1/room-types";

    private static object Body(string ten, int sucChua = 2, long donGia = 500_000, long phuThu = 100_000, decimal? dienTich = 25, string? giuong = "1 giường đôi", string? tienNghi = "Wifi, Điều hòa", string? moTa = "Mô tả")
        => new { tenLoai = ten, soNguoiTieuChuan = sucChua, donGia, phuThu, dienTich, loaiGiuong = giuong, tienNghi, moTa };

    private async Task<RoomTypeDto> TaoOkAsync(string ten, int sucChua = 2, long donGia = 500_000, long phuThu = 100_000)
    {
        var kq = await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body(ten, sucChua, donGia, phuThu));
        Assert.True(kq.Status == HttpStatusCode.Created, $"setup tạo loại '{ten}': {(int)kq.Status} {kq.Raw}");
        return kq.Doc<RoomTypeDto>()!;
    }

    private async Task<RoomTypeCatalogDto> DongCatalogAsync(string maLoai)
        => (await ThuAsync(HttpMethod.Get, $"{U}/catalog", AuthQuanLy)).Doc<List<RoomTypeCatalogDto>>()!.Single(x => x.MaLoai == maLoai);



    [Fact]
    public async Task LP02_TaoDung_ChuanHoaVaGhiNhatKy()
    {
        await DangNhapCacVaiTroAsync();
        var kq = Mong("LP-02 tạo đủ trường", await ThuAsync(HttpMethod.Post, U, AuthQuanLy,
            Body("  D2 LP Chuẩn Hóa  ", 3, 750_000, 150_000, 32.5m, "  2 giường đơn  ", " Wifi ;  Điều hòa\nWifi,  Tivi ,, ", "  Phòng rộng  ")), HttpStatusCode.Created);
        var l = kq.Doc<RoomTypeDto>()!;
        Khang("LP-02 mã dạng LPxx", l.MaLoai.StartsWith("LP"), l.MaLoai);
        KhangBang("LP-02 tên cắt khoảng trắng", "D2 LP Chuẩn Hóa", l.TenLoai);
        KhangBang("LP-02 loại giường cắt khoảng trắng", "2 giường đơn", l.LoaiGiuong);
        KhangBang("LP-02 tiện nghi gọn: bỏ trùng, bỏ rỗng, thống nhất dấu phẩy", "Wifi, Điều hòa, Tivi", l.TienNghi);
        KhangBang("LP-02 mô tả cắt khoảng trắng", "Phòng rộng", l.MoTa);
        KhangBang("LP-02 diện tích", 32.5m, l.DienTich);
        KhangBang("LP-02 đơn giá", 750_000m, l.DonGia);
        var doc = (await ThuAsync(HttpMethod.Get, $"{U}/{l.MaLoai}", null)).Doc<RoomTypeDto>()!;
        KhangBang("LP-02 đọc lại: tên", l.TenLoai, doc.TenLoai);
        var cat = await DongCatalogAsync(l.MaLoai);
        KhangBang("LP-02 catalog: chưa có phòng", 0, cat.SoPhong);
        Khang("LP-02 catalog: xóa được", cat.CoTheXoa && cat.LyDoKhongXoa is null, cat.LyDoKhongXoa);
        var nk = await NhatKyAsync($"q={l.MaLoai}");
        Khang("LP-02 nhật ký TAO_LOAI_PHONG", nk.Any(x => x.HanhDong == "TAO_LOAI_PHONG" && x.ChiTiet!.Contains("750000")), JsonSerializer.Serialize(nk.Select(x => x.HanhDong)));
        var toiThieu = Mong("LP-02 tạo tối thiểu", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("D2 LP Tối Thiểu", dienTich: null, giuong: null, tienNghi: null, moTa: null)), HttpStatusCode.Created).Doc<RoomTypeDto>()!;
        Khang("LP-02 trường tùy chọn null", toiThieu.DienTich is null && toiThieu.LoaiGiuong is null && toiThieu.TienNghi is null && toiThieu.MoTa is null, JsonSerializer.Serialize(toiThieu));
        var rong = Mong("LP-02 chuỗi rỗng ở trường tùy chọn → null", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("D2 LP Chuỗi Rỗng", giuong: "", tienNghi: "", moTa: "  ")), HttpStatusCode.Created).Doc<RoomTypeDto>()!;
        Khang("LP-02 chuỗi rỗng được chuẩn hóa về null", rong.LoaiGiuong is null && rong.TienNghi is null && rong.MoTa is null, JsonSerializer.Serialize(rong));
        Mong("LP-02 tên 2 ký tự", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("Ab")), HttpStatusCode.Created);
        Mong("LP-02 tên 50 ký tự", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("D2 LP " + new string('N', 44))), HttpStatusCode.Created);
        Mong("LP-02 sức chứa 1", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("D2 LP Sức 1", 1)), HttpStatusCode.Created);
        Mong("LP-02 sức chứa 20", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("D2 LP Sức 20", 20)), HttpStatusCode.Created);
        Mong("LP-02 đơn giá 100.000.000", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("D2 LP Giá Max", donGia: 100_000_000)), HttpStatusCode.Created);
        Mong("LP-02 phụ thu 0", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("D2 LP Phụ Thu 0", phuThu: 0)), HttpStatusCode.Created);
        Mong("LP-02 phụ thu 50.000.000", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("D2 LP Phụ Thu Max", phuThu: 50_000_000)), HttpStatusCode.Created);
        Mong("LP-02 diện tích 5", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("D2 LP DT 5", dienTich: 5)), HttpStatusCode.Created);
        Mong("LP-02 diện tích 1000", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("D2 LP DT 1000", dienTich: 1000)), HttpStatusCode.Created);
        Mong("LP-02 tiện nghi mỗi mục 50 ký tự", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("D2 LP TN 50", tienNghi: new string('t', 50))), HttpStatusCode.Created);
        Mong("LP-02 mô tả 1000 ký tự", await ThuAsync(HttpMethod.Post, U, AuthQuanLy, Body("D2 LP Mô Tả Dài", moTa: new string('m', 1000))), HttpStatusCode.Created);
        KetThuc();
    }

}
