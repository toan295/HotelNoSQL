using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Promotions;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerDeepPromotionTests : ManagerDeepBase
{
    public ManagerDeepPromotionTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string P = "/api/v1/promotions";

    private static object Km(string ten, string loai = "PHAN_TRAM", decimal? giaTri = 10m, int batDau = -1, int ketThuc = 30, int? luot = null, string? maLoai = null,
        int? soDem = null, decimal? tienToiThieu = null, string? dieuKien = null)
        => new
        {
            tenKM = ten, loaiKM = loai, giaTri, ngayBatDau = Ngay(HomNay.AddDays(batDau)), ngayKetThuc = Ngay(HomNay.AddDays(ketThuc)),
            soLuongGioiHan = luot, maLoaiApDung = maLoai, soDemToiThieu = soDem, tongTienToiThieu = tienToiThieu, dieuKien
        };

    private async Task<PromotionDto> TaoOkAsync(object body)
    {
        var kq = await ThuAsync(HttpMethod.Post, P, AuthQuanLy, body);
        Assert.True(kq.Status == HttpStatusCode.Created, $"setup tạo khuyến mãi: {(int)kq.Status} {kq.Raw}");
        return kq.Doc<PromotionDto>()!;
    }

    private async Task<PromotionDto> LayAsync2(string ma) => (await ThuAsync(HttpMethod.Get, $"{P}/{ma}", AuthQuanLy)).Doc<PromotionDto>()!;

    private Task<KetQua> DatAsync(string maKhach, string maLoai, int batDau, int soDem, string? maKM, int soPhong = 1, AuthenticationHeaderValue? auth = null)
        => ThuAsync(HttpMethod.Post, "/api/v1/bookings", auth ?? AuthLeTan, new CreateBookingRequest
        {
            LoaiDatPhong = soPhong > 1 ? "DOAN" : "CA_NHAN", MaKhach = maKhach, NgayDonDuKien = HomNay.AddDays(batDau), NgayTraDuKien = HomNay.AddDays(batDau + soDem),
            PhongCanDat = new List<BookingRoomRequest> { new() { MaLoai = maLoai, SoLuong = soPhong } }, MaKhuyenMai = maKM
        });



    [Fact]
    public async Task KM02_TaoDung_ChuanHoaVaGhiNhatKy()
    {
        await DangNhapCacVaiTroAsync();
        var loai = (await TaoLoaiPhongGiaAsync("D2 KM Phạm vi", 500_000m)).MaLoai;
        var pt = Mong("KM-02 phần trăm", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("  D2 KM Phần trăm  ", "PHAN_TRAM", 15m, soDem: 2, tienToiThieu: 1_000_000m, luot: 50, maLoai: loai, dieuKien: "  Áp dụng cuối tuần  ")), HttpStatusCode.Created).Doc<PromotionDto>()!;
        KhangBang("KM-02 tên cắt khoảng trắng", "D2 KM Phần trăm", pt.TenKM);
        KhangBang("KM-02 PhanTramKM đồng bộ với giá trị", 15m, pt.PhanTramKM);
        KhangBang("KM-02 điều kiện cắt khoảng trắng", "Áp dụng cuối tuần", pt.DieuKien);
        KhangBang("KM-02 số lượt dùng khởi tạo 0", 0, pt.SoLuongDaSuDung);
        KhangBang("KM-02 tên loại áp dụng", "D2 KM Phạm vi", pt.TenLoaiApDung);
        Khang("KM-02 mã dạng KMxx", pt.MaKM.StartsWith("KM"), pt.MaKM);
        Khang("KM-02 xóa được khi chưa dùng", pt.CoTheXoa && !pt.DaSuDung && pt.LyDoKhoa is null, pt.LyDoKhoa);
        var tien = Mong("KM-02 số tiền cố định", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM Số tiền", "SO_TIEN_CO_DINH", 200_000m)), HttpStatusCode.Created).Doc<PromotionDto>()!;
        KhangBang("KM-02 giá trị tiền", 200_000m, tien.GiaTri);
        var qua = Mong("KM-02 quà tặng", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM Quà", "QUA_TANG", null, dieuKien: "Tặng 1 bữa sáng")), HttpStatusCode.Created).Doc<PromotionDto>()!;
        Khang("KM-02 quà tặng không có giá trị tiền", qua.GiaTri is null && qua.PhanTramKM is null, JsonSerializer.Serialize(qua));
        Mong("KM-02 quà tặng kèm giá trị (bị bỏ qua)", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM Quà Có Giá", "QUA_TANG", 500m, dieuKien: "Tặng nước")), HttpStatusCode.Created);
        Mong("KM-02 loại viết thường", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM Thường", "phan_tram", 5m)), HttpStatusCode.Created);
        Mong("KM-02 phần trăm 100", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM 100", "PHAN_TRAM", 100m)), HttpStatusCode.Created);
        Mong("KM-02 phần trăm 0.5", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM 0.5", "PHAN_TRAM", 0.5m)), HttpStatusCode.Created);
        Mong("KM-02 số tiền 1", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM 1 đồng", "SO_TIEN_CO_DINH", 1m)), HttpStatusCode.Created);
        Mong("KM-02 số tiền 100.000.000", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM Tiền Max", "SO_TIEN_CO_DINH", 100_000_000m)), HttpStatusCode.Created);
        Mong("KM-02 ngày bắt đầu = kết thúc", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM Một ngày", batDau: 3, ketThuc: 3)), HttpStatusCode.Created);
        Mong("KM-02 số lượt 1", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM Một lượt", luot: 1)), HttpStatusCode.Created);
        Mong("KM-02 số đêm tối thiểu 365", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM 365 đêm", soDem: 365)), HttpStatusCode.Created);
        Mong("KM-02 tên 100 ký tự", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM " + new string('K', 94))), HttpStatusCode.Created);
        Mong("KM-02 tên 3 ký tự", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("K3K")), HttpStatusCode.Created);
        Mong("KM-02 điều kiện 255 ký tự", await ThuAsync(HttpMethod.Post, P, AuthQuanLy, Km("D2 KM ĐK Dài", dieuKien: new string('d', 255))), HttpStatusCode.Created);
        var nk = await NhatKyAsync($"q={pt.MaKM}");
        Khang("KM-02 nhật ký TAO_KHUYEN_MAI", nk.Any(x => x.HanhDong == "TAO_KHUYEN_MAI" && x.ChiTiet!.Contains("giaTri=15")), JsonSerializer.Serialize(nk.Select(x => x.HanhDong)));
        Khang("KM-02 khuyến mãi mới có trong danh sách quản lý", (await ThuAsync(HttpMethod.Get, P, AuthQuanLy)).Doc<List<PromotionDto>>()!.Any(x => x.MaKM == pt.MaKM), "");
        KetThuc();
    }


}
