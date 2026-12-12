using System.Net;
using HotelNoSQL.Api.DTOs.Bookings;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class UiFeedbackApiTests : ReceptionistDeep2Base
{
    public UiFeedbackApiTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private async Task<string> TaoKhuyenMaiAsync(string ten, string loai, decimal giaTri, int? gioiHan = null, string? maLoaiApDung = null)
    {
        var tao = await ThuAsync(HttpMethod.Post, "/api/v1/promotions", AuthQuanLy, new
        {
            tenKM = ten, phanTramKM = loai == "PHAN_TRAM" ? giaTri : (decimal?)null, giaTri, loaiKM = loai,
            ngayBatDau = HomNay.AddDays(-1), ngayKetThuc = HomNay.AddDays(60), soLuongGioiHan = gioiHan, maLoaiApDung
        });
        Mong($"tạo khuyến mãi {ten}", tao, HttpStatusCode.Created);
        return tao.Data().GetProperty("maKM").GetString()!;
    }

    private async Task<int> LuotDaDungAsync(string maKM)
        => (await ThuAsync(HttpMethod.Get, $"/api/v1/promotions/{maKM}", AuthQuanLy)).Data().GetProperty("soLuongDaSuDung").GetInt32();

    private Task<KetQua> DatAsync(string maKhach, string maLoai, int dem, params string[] maKms)
        => ThuAsync(HttpMethod.Post, "/api/v1/bookings", AuthLeTan, new
        {
            loaiDatPhong = "CA_NHAN", maKhach, ngayDonDuKien = HomNay.AddDays(5), ngayTraDuKien = HomNay.AddDays(5 + dem),
            phongCanDat = new[] { new { maLoai, soLuong = 1 } }, maKhuyenMais = maKms
        });


    [Fact]
    public async Task UF01_NhieuKhuyenMai_BaoGiaVaDatPhong()
    {
        await DangNhap2Async();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("UF KM", 1_000_000m, "UF101", "UF102", "UF103", "UF104");
        var khach = await TaoKhachAsync(AuthLeTan, "0389770001");
        var kmA = await TaoKhuyenMaiAsync("UF KM 10 phan tram", "PHAN_TRAM", 10);
        var kmB = await TaoKhuyenMaiAsync("UF KM 50k", "SO_TIEN_CO_DINH", 50_000m, gioiHan: 5);
        var kmC = await TaoKhuyenMaiAsync("UF KM 5 phan tram", "PHAN_TRAM", 5);
        var kmD = await TaoKhuyenMaiAsync("UF KM 20 phan tram", "PHAN_TRAM", 20);

        var bg = await ThuAsync(HttpMethod.Post, "/api/v1/bookings/quote", AuthLeTan, new
        {
            loaiDatPhong = "CA_NHAN", maKhach = khach, ngayDonDuKien = HomNay.AddDays(5), ngayTraDuKien = HomNay.AddDays(7),
            phongCanDat = new[] { new { maLoai, soLuong = 1 } }, maKhuyenMais = new[] { kmA, kmB }
        });
        Mong("UF-01a báo giá hai khuyến mãi", bg, HttpStatusCode.OK);
        if (bg.Status == HttpStatusCode.OK)
        {
            KhangBang("UF-01a2", 2, bg.Data().GetProperty("khuyenMais").GetArrayLength(), "báo giá liệt kê hai khuyến mãi");
            KhangBang("UF-01a3", 250_000m, bg.Data().GetProperty("tongKhuyenMai").GetDecimal(), "tổng giảm = 200.000 + 50.000");
            KhangBang("UF-01a4", 1_750_000m, bg.Data().GetProperty("tongSauKhuyenMai").GetDecimal(), "còn lại sau giảm");
        }

        var luotB0 = await LuotDaDungAsync(kmB);
        var dat = await DatAsync(khach, maLoai, 2, kmA, kmB);
        Mong("UF-01b đặt phòng với hai khuyến mãi", dat, HttpStatusCode.Created);
        if (dat.Status == HttpStatusCode.Created)
        {
            var ma = dat.Data().GetProperty("maPhieuDat").GetString()!;
            var ct = await ThuAsync(HttpMethod.Get, $"/api/v1/bookings/{ma}", AuthLeTan);
            KhangBang("UF-01b2", 250_000m, ct.Data().GetProperty("tongKhuyenMai").GetDecimal(), "phiếu ghi tổng khuyến mãi của cả hai");
            KhangBang("UF-01b3", luotB0 + 1, await LuotDaDungAsync(kmB), "lượt dùng của khuyến mãi thứ hai tăng 1");
            var thongTin = await ThuAsync(HttpMethod.Get, $"/api/v1/promotions/{kmA}/usage", AuthQuanLy);
            Khang("UF-01b4", thongTin.Status == HttpStatusCode.OK && thongTin.Data().EnumerateArray().Any(x => x.GetProperty("maPhieuDat").GetString() == ma), "khuyến mãi thứ nhất ghi nhận phiếu đã dùng");
        }

        var cu = await TaoPhieuDatAsync(AuthLeTan, khach, maLoai, 1, HomNay.AddDays(20), HomNay.AddDays(21), kmC);
        KhangBang("UF-01c", 50_000m, cu.TongKhuyenMai, "trường maKhuyenMai cũ vẫn áp dụng 5% của 1.000.000");

        var qua = await DatAsync(khach, maLoai, 1, kmA, kmB, kmC, kmD);
        Mong("UF-01d bốn khuyến mãi", qua, HttpStatusCode.BadRequest, "QUA_NHIEU_KHUYEN_MAI");
        var lap = await DatAsync(khach, maLoai, 1, kmC, kmC.ToLowerInvariant());
        Mong("UF-01e cùng một khuyến mãi gửi hai lần chỉ tính một", lap, HttpStatusCode.Created);
        if (lap.Status == HttpStatusCode.Created)
            KhangBang("UF-01e2", 50_000m, lap.Data().GetProperty("tongKhuyenMai").GetDecimal(), "tính một lần (5% của 1.000.000)");
        var la = await DatAsync(khach, maLoai, 1, kmA, "KM-KHONG-CO");
        Mong("UF-01f mã khuyến mãi lạ trong danh sách", la, HttpStatusCode.NotFound, "KHONG_TIM_THAY_KHUYEN_MAI");

        var kmHet = await TaoKhuyenMaiAsync("UF KM het luot", "SO_TIEN_CO_DINH", 10_000m, gioiHan: 1);
        var luotA0 = await LuotDaDungAsync(kmA);
        Mong("UF-01g dùng hết lượt", await DatAsync(khach, maLoai, 1, kmHet), HttpStatusCode.Created);
        var hetLuot = await DatAsync(khach, maLoai, 1, kmA, kmHet);
        Mong("UF-01h một khuyến mãi hết lượt", hetLuot, HttpStatusCode.Conflict, "KHUYEN_MAI_HET_LUOT");
        KhangBang("UF-01h2", luotA0, await LuotDaDungAsync(kmA), "đặt phòng thất bại không tiêu hao lượt khuyến mãi còn lại");

        var (loaiRe, _) = await TaoLoaiPhongGiaAsync("UF KM re", 100_000m, "UF111", "UF112");
        var kmLon1 = await TaoKhuyenMaiAsync("UF KM lon 1", "SO_TIEN_CO_DINH", 80_000m);
        var kmLon2 = await TaoKhuyenMaiAsync("UF KM lon 2", "SO_TIEN_CO_DINH", 80_000m);
        var re = await DatAsync(khach, loaiRe, 1, kmLon1, kmLon2);
        Mong("UF-01i hai khuyến mãi lớn hơn tiền phòng", re, HttpStatusCode.Created);
        if (re.Status == HttpStatusCode.Created)
            KhangBang("UF-01i2", 100_000m, re.Data().GetProperty("tongKhuyenMai").GetDecimal(), "tổng giảm bị chặn ở đúng tiền phòng (100.000)");
        KetThuc();
    }



    [Fact]
    public async Task UF03_PhongDaGiu_CoTenLoaiPhong()
    {
        await DangNhap2Async();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("UF Loai Ten", 400_000m, "UF131", "UF132");
        var khach = await TaoKhachAsync(AuthLeTan, "0389770003");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, khach, maLoai, 2, HomNay.AddDays(9), HomNay.AddDays(10));
        var ct = await ThuAsync(HttpMethod.Get, $"/api/v1/bookings/{phieu.MaPhieuDat}", AuthLeTan);
        Mong("UF-03a xem phiếu", ct, HttpStatusCode.OK);
        if (ct.Status == HttpStatusCode.OK)
        {
            var phong = ct.Data().GetProperty("phongDaGiu").EnumerateArray().ToList();
            KhangBang("UF-03b", 2, phong.Count, "hai phòng giữ");
            Khang("UF-03c", phong.All(x => x.GetProperty("tenLoai").GetString() == "UF Loai Ten" && x.GetProperty("maLoai").GetString() == maLoai), "mỗi phòng nêu cả mã loại và TÊN loại phòng");
        }
        KetThuc();
    }



}
