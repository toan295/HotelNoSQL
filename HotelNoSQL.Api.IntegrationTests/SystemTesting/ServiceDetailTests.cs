using System.Net;
using System.Net.Http.Headers;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Services;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ServiceDetailTests : SystemTestBase
{
    public ServiceDetailTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private async Task<ServiceDto> TaoDichVuAsync(AuthenticationHeaderValue authQuanLy, string ten)
        => await DocDataAsync<ServiceDto>(await GuiAsync(HttpMethod.Post, "/api/v1/services", authQuanLy,
            new ServiceRequest { TenDV = ten, GiaDV = 10_000m, DonViTinh = "Lần" }), HttpStatusCode.Created);

    private static ServiceDetailRequest Muc(string tieuDe, string noiDung = "Nội dung", int thuTu = 1, bool hien = true)
        => new() { TieuDe = tieuDe, NoiDung = noiDung, ThuTu = thuTu, ConHienThi = hien };

    [Fact]
    public async Task DuLieuMau_MoiDichVuMauDeuCoChiTiet_VaApiCongKhaiTraKem()
    {
        var response = await Client.GetAsync("/api/v1/services");
        var dsDichVu = await DocDataAsync<List<ServiceDto>>(response, HttpStatusCode.OK);

        foreach (var ma in new[] { "DV01", "DV02", "DV03", "DV04", "DV05", "DV06", "DV07" })
        {
            var dv = dsDichVu.Single(x => x.MaDV == ma);
            Assert.NotEmpty(dv.ChiTiets);
            Assert.All(dv.ChiTiets, c => Assert.True(c.ConHienThi));
            Assert.Equal(dv.ChiTiets.OrderBy(c => c.ThuTu).ThenBy(c => c.MaCTDV).Select(c => c.MaCTDV), dv.ChiTiets.Select(c => c.MaCTDV));
        }
    }

    [Fact]
    public async Task ChiTiet_PhanQuyen_ChiQuanLyXemDayDuVaChinhSua()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var authLeTan = await DangNhapAsync("letan");
        var dv = await TaoDichVuAsync(authQuanLy, "CTDV Quyền");
        var url = $"/api/v1/services/{dv.MaDV}/details";

        var khongToken = await Client.GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, khongToken.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GuiAsync(HttpMethod.Get, url, authLeTan)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GuiAsync(HttpMethod.Post, url, authLeTan, Muc("Thử"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GuiAsync(HttpMethod.Put, url + "/CT001", authLeTan, Muc("Thử"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GuiAsync(HttpMethod.Delete, url + "/CT001", authLeTan)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await GuiAsync(HttpMethod.Post, url, authQuanLy, Muc("Thử"))).StatusCode);
    }

    [Fact]
    public async Task ChiTiet_ThemSuaXoa_VaKiemTraDuLieu()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var dv = await TaoDichVuAsync(authQuanLy, "CTDV CRUD");
        var url = $"/api/v1/services/{dv.MaDV}/details";

        Assert.Empty(dv.ChiTiets);

        var moi = await DocDataAsync<ServiceDetailDto>(await GuiAsync(HttpMethod.Post, url, authQuanLy, Muc("  Thời gian phục vụ  ", "  06:00 - 22:00  ", 2)), HttpStatusCode.Created);
        Assert.Equal("Thời gian phục vụ", moi.TieuDe);
        Assert.Equal("06:00 - 22:00", moi.NoiDung);
        Assert.Equal(dv.MaDV, moi.MaDV);
        Assert.Matches("^CT[0-9]{3,}$", moi.MaCTDV);

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, url, authQuanLy, Muc("   ")), HttpStatusCode.BadRequest, "TIEU_DE_TRONG");
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, url, authQuanLy, Muc("Khác", "   ")), HttpStatusCode.BadRequest, "NOI_DUNG_TRONG");
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, url, authQuanLy, Muc(new string('a', 101))), HttpStatusCode.BadRequest, "DU_LIEU_KHONG_HOP_LE");
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, url, authQuanLy, Muc("Khác", new string('a', 501))), HttpStatusCode.BadRequest, "DU_LIEU_KHONG_HOP_LE");
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, url, authQuanLy, Muc("Khác", "x", -1)), HttpStatusCode.BadRequest, "DU_LIEU_KHONG_HOP_LE");
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, "/api/v1/services/DV_KHONG_CO/details", authQuanLy, Muc("Thử")), HttpStatusCode.NotFound, "KHONG_TIM_THAY_DICH_VU");

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, url, authQuanLy, Muc("THỜI GIAN PHỤC VỤ")), HttpStatusCode.Conflict, "TIEU_DE_CHI_TIET_TRUNG");

        var daSua = await DocDataAsync<ServiceDetailDto>(await GuiAsync(HttpMethod.Put, $"{url}/{moi.MaCTDV}", authQuanLy, Muc("Giờ phục vụ", "24/7", 5)), HttpStatusCode.OK);
        Assert.Equal(("Giờ phục vụ", "24/7", 5), (daSua.TieuDe, daSua.NoiDung, daSua.ThuTu));
        var muc2 = await DocDataAsync<ServiceDetailDto>(await GuiAsync(HttpMethod.Post, url, authQuanLy, Muc("Lưu ý", "Đặt trước", 3)), HttpStatusCode.Created);
        await DocLoiAsync(await GuiAsync(HttpMethod.Put, $"{url}/{muc2.MaCTDV}", authQuanLy, Muc("Giờ phục vụ")), HttpStatusCode.Conflict, "TIEU_DE_CHI_TIET_TRUNG");
        Assert.Equal(HttpStatusCode.OK, (await GuiAsync(HttpMethod.Put, $"{url}/{muc2.MaCTDV}", authQuanLy, Muc("Lưu ý", "Đã sửa", 3))).StatusCode);
        var dvKhac = await TaoDichVuAsync(authQuanLy, "CTDV Khác");
        await DocLoiAsync(await GuiAsync(HttpMethod.Put, $"/api/v1/services/{dvKhac.MaDV}/details/{moi.MaCTDV}", authQuanLy, Muc("Z")), HttpStatusCode.NotFound, "KHONG_TIM_THAY_CHI_TIET_DICH_VU");
        await DocLoiAsync(await GuiAsync(HttpMethod.Delete, $"{url}/CT99999", authQuanLy), HttpStatusCode.NotFound, "KHONG_TIM_THAY_CHI_TIET_DICH_VU");

        Assert.Equal(HttpStatusCode.Created, (await GuiAsync(HttpMethod.Post, $"/api/v1/services/{dvKhac.MaDV}/details", authQuanLy, Muc("Giờ phục vụ"))).StatusCode);

        var ds = await DocDataAsync<List<ServiceDetailDto>>(await GuiAsync(HttpMethod.Get, url, authQuanLy), HttpStatusCode.OK);
        Assert.Equal(new[] { "Lưu ý", "Giờ phục vụ" }, ds.Select(x => x.TieuDe));

        Assert.Equal(HttpStatusCode.NoContent, (await GuiAsync(HttpMethod.Delete, $"{url}/{moi.MaCTDV}", authQuanLy)).StatusCode);
        await DocLoiAsync(await GuiAsync(HttpMethod.Delete, $"{url}/{moi.MaCTDV}", authQuanLy), HttpStatusCode.NotFound, "KHONG_TIM_THAY_CHI_TIET_DICH_VU");
    }

    [Fact]
    public async Task ChiTiet_MucAn_ChiQuanLyThay_ApiCongKhaiKhongTraVe()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var dv = await TaoDichVuAsync(authQuanLy, "CTDV Ẩn");
        var url = $"/api/v1/services/{dv.MaDV}/details";
        await DocDataAsync<ServiceDetailDto>(await GuiAsync(HttpMethod.Post, url, authQuanLy, Muc("Đang hiện", "a", 1, true)), HttpStatusCode.Created);
        var an = await DocDataAsync<ServiceDetailDto>(await GuiAsync(HttpMethod.Post, url, authQuanLy, Muc("Đang ẩn", "b", 2, false)), HttpStatusCode.Created);

        var congKhai = (await DocDataAsync<List<ServiceDto>>(await Client.GetAsync("/api/v1/services"), HttpStatusCode.OK)).Single(x => x.MaDV == dv.MaDV);
        Assert.Equal(new[] { "Đang hiện" }, congKhai.ChiTiets.Select(x => x.TieuDe));

        var quanLy = await DocDataAsync<List<ServiceDetailDto>>(await GuiAsync(HttpMethod.Get, url, authQuanLy), HttpStatusCode.OK);
        Assert.Equal(2, quanLy.Count);

        await DocDataAsync<ServiceDetailDto>(await GuiAsync(HttpMethod.Put, $"{url}/{an.MaCTDV}", authQuanLy, Muc("Đang ẩn", "b", 2, true)), HttpStatusCode.OK);
        congKhai = (await DocDataAsync<List<ServiceDto>>(await Client.GetAsync("/api/v1/services"), HttpStatusCode.OK)).Single(x => x.MaDV == dv.MaDV);
        Assert.Equal(2, congKhai.ChiTiets.Count);
    }

    [Fact]
    public async Task ChiTiet_XoaDichVu_XoaLuonChiTiet()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var dv = await TaoDichVuAsync(authQuanLy, "CTDV Xóa");
        await DocDataAsync<ServiceDetailDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/services/{dv.MaDV}/details", authQuanLy, Muc("Mục 1")), HttpStatusCode.Created);

        Assert.Equal(HttpStatusCode.NoContent, (await GuiAsync(HttpMethod.Delete, $"/api/v1/services/{dv.MaDV}", authQuanLy)).StatusCode);

        var conLai = await DocCsdlAsync(db => db.ChiTietDichVus.CountAsync(x => x.MaDV == dv.MaDV));
        Assert.Equal(0, conLai);
    }

    [Fact]
    public async Task ThanhToan_HinhThucThe_KhongConDuocChap_NhanChuyenKhoanKhaiTayVanBiChan()
    {
        var authKeToan = await DangNhapAsync("letan");
        var maHD = await DocCsdlAsync(db => db.HoaDons.Select(x => x.MaHD).FirstAsync());

        foreach (var hinhThuc in new[] { "THE", "the", "Visa", "2", "7" })
            await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/invoices/{maHD}/payments", authKeToan,
                new PaymentRequest { HinhThucThanhToan = hinhThuc, SoTien = 1000m }), HttpStatusCode.BadRequest, "HINH_THUC_THANH_TOAN_KHONG_HOP_LE");

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/invoices/{maHD}/payments", authKeToan,
            new PaymentRequest { HinhThucThanhToan = "CHUYEN_KHOAN", SoTien = 1000m }), HttpStatusCode.BadRequest, "CHUYEN_KHOAN_PHAI_QUA_QR");
    }

    [Fact]
    public async Task DuLieuMau_KhongConThanhToanBangThe_MoiThanhToanChuyenKhoanDeuCoBanGhiDoiSoat()
    {
        var (soThe, chuyenKhoanThieuDoiSoat) = await DocCsdlAsync(async db =>
        {
            var soThe = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM ChiTietThanhToans WHERE HinhThucThanhToan = 'THE'").SingleAsync()
                      + await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM HoaDons WHERE HinhThucThanhToan = 'THE'").SingleAsync();
            var thieu = await db.ChiTietThanhToans
                .Where(x => x.HinhThucThanhToan == HotelNoSQL.Domain.Enums.HinhThucThanhToan.CHUYEN_KHOAN && x.MaThanhToan <= 18)
                .CountAsync(x => !db.ThongBaoNganHangs.Any(t => t.MaGiaoDichNganHang == x.MaGiaoDich));
            return (soThe, thieu);
        });

        Assert.Equal(0, soThe);
        Assert.Equal(0, chuyenKhoanThieuDoiSoat);
    }
}
