using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Chatbot;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Guests;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Reports;
using HotelNoSQL.Api.DTOs.RoomTypes;
using HotelNoSQL.Api.DTOs.Stays;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class RequirementCoverageTests : SystemTestBase
{
    private const string MatKhauKhach = "KhachK8D5@2026";

    public RequirementCoverageTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private async Task<HttpResponseMessage> DangKyAsync(string soDT, string? email = null, string hoTen = "Khách K8D5")
        => await Client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest { HoTen = hoTen, SoDT = soDT, Email = email ?? $"{soDT}@test.example.com", MatKhau = MatKhauKhach });

    private async Task<LoginResultDto> DangNhapDayDuAsync(string tenDangNhap, string matKhau)
        => await DocDataAsync<LoginResultDto>(await Client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest { TenDangNhap = tenDangNhap, MatKhau = matKhau }), HttpStatusCode.OK);


    [Fact]
    public async Task CN04_BR_01_Refresh_CapTokenMoi_LogoutVoHieuHoaRefreshToken()
    {
        var dangNhap = await DangNhapDayDuAsync("quanly", "Demo@123");

        var lamMoi = await DocDataAsync<RefreshResultDto>(await Client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest { RefreshToken = dangNhap.RefreshToken }), HttpStatusCode.OK);
        Assert.False(string.IsNullOrEmpty(lamMoi.AccessToken));
        Assert.InRange(lamMoi.ExpiresInMinutes, 30, 60);
        await DocDataAsync<object>(await GuiAsync(HttpMethod.Get, "/api/v1/reports/revenue?from=2026-01-01&to=2026-01-31",
            new AuthenticationHeaderValue("Bearer", lamMoi.AccessToken)), HttpStatusCode.OK);

        await DocDataAsync<object?>(await GuiAsync(HttpMethod.Post, "/api/v1/auth/logout", new AuthenticationHeaderValue("Bearer", dangNhap.AccessToken)), HttpStatusCode.OK);
        await DocLoiAsync(await Client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest { RefreshToken = dangNhap.RefreshToken }),
            HttpStatusCode.Unauthorized, "REFRESH_TOKEN_KHONG_HOP_LE");
    }

    [Fact]
    public async Task CN04_BR_03_TuDangKy_ChiLaKhachHang_KhongVaoDuocChucNangNhanVien()
    {
        await DocDataAsync<RegisterResultDto>(await DangKyAsync("0394000101"), HttpStatusCode.Created);
        var token = await DangNhapDayDuAsync("0394000101", MatKhauKhach);

        var auth = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        await DocDataAsync<object>(await GuiAsync(HttpMethod.Get, "/api/v1/users/me", auth), HttpStatusCode.OK);
        await DocLoiAsync(await GuiAsync(HttpMethod.Get, "/api/v1/guests", auth), HttpStatusCode.Forbidden, "KHONG_CO_QUYEN");
        Assert.Equal(Domain.Enums.LoaiTaiKhoan.KHACH_HANG,
            await DocCsdlAsync(db => db.TaiKhoans.Where(x => x.TenDN == "0394000101").Select(x => x.LoaiTaiKhoan).SingleAsync()));
    }

    [Fact]
    public async Task CN02_BR_01_DangKy_SoDTSaiDinhDang_Tra400()
        => await DocLoiAsync(await DangKyAsync("09abc"), HttpStatusCode.BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE");

    [Fact]
    public async Task CN02_BR_01_DangKy_EmailDaThuocTaiKhoanKhac_Tra409()
    {
        const string email = "trungemail.k8d5@example.com";
        await DocDataAsync<RegisterResultDto>(await DangKyAsync("0394000111", email), HttpStatusCode.Created);

        await DocLoiAsync(await DangKyAsync("0394000112", email), HttpStatusCode.Conflict, "EMAIL_DA_TON_TAI");
    }

    [Fact]
    public async Task CN02_BR_01_KhachDoiEmailSangEmailTaiKhoanKhac_Tra409()
    {
        await DocDataAsync<RegisterResultDto>(await DangKyAsync("0394000141", "chu.that.k8d5@example.com"), HttpStatusCode.Created);
        await DocDataAsync<RegisterResultDto>(await DangKyAsync("0394000142"), HttpStatusCode.Created);
        var auth = new AuthenticationHeaderValue("Bearer", (await DangNhapDayDuAsync("0394000142", MatKhauKhach)).AccessToken);

        await DocLoiAsync(await GuiAsync(HttpMethod.Put, "/api/v1/users/me", auth,
            new { hoTen = "Khách K8D5", soDT = "0394000142", email = "chu.that.k8d5@example.com" }), HttpStatusCode.Conflict, "EMAIL_DA_TON_TAI");
    }

    [Fact]
    public async Task DangNhapBangEmail_EmailTrungHoSoKhachKhongTaiKhoan_VanDangNhapDuoc()
    {
        const string email = "hoso.truoc.k8d5@example.com";
        var authLeTan = await DangNhapAsync("letan");
        await DocDataAsync<GuestDto>(await GuiAsync(HttpMethod.Post, "/api/v1/guests", authLeTan,
            new GuestRequest { HoTen = "Hồ sơ lập tại quầy", SoDT = "0394000121", Email = email }), HttpStatusCode.Created);

        await DocDataAsync<RegisterResultDto>(await DangKyAsync("0394000122", email), HttpStatusCode.Created);

        var dangNhap = await DangNhapDayDuAsync(email, MatKhauKhach);
        Assert.False(string.IsNullOrEmpty(dangNhap.AccessToken));
    }

    [Fact]
    public async Task CN02_BR_02_Sai5Lan_KhoaTaiKhoan_KhongTuMoKhoa()
    {
        await DocDataAsync<RegisterResultDto>(await DangKyAsync("0394000131"), HttpStatusCode.Created);

        for (var lan = 1; lan <= 4; lan++)
            await DocLoiAsync(await Client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest { TenDangNhap = "0394000131", MatKhau = "Sai@12345" }),
                HttpStatusCode.Unauthorized, "SAI_TAI_KHOAN_MAT_KHAU");
        await DocLoiAsync(await Client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest { TenDangNhap = "0394000131", MatKhau = "Sai@12345" }),
            (HttpStatusCode)423, "TAI_KHOAN_BI_KHOA");
        await DocLoiAsync(await Client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest { TenDangNhap = "0394000131", MatKhau = MatKhauKhach }),
            (HttpStatusCode)423, "TAI_KHOAN_BI_KHOA");
    }


    [Fact]
    public async Task CN04_BR_05_TonPhong_KhoangNuaMo_BienKeSat()
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D5 Tồn phòng biên", "5101");
        var d = HomNay.AddDays(90);
        var giu = await TaoPhieuDatAsync(authLeTan, await TaoKhachAsync(authLeTan, "0394000201"), maLoai, 1, d, d.AddDays(2));
        await XacNhanCocAsync(authLeTan, giu.MaPhieuDat);

        async Task<int> TonAsync(DateOnly tu, DateOnly den)
        {
            var ds = await DocDataAsync<List<RoomTypeAvailabilityDto>>(await Client.GetAsync($"/api/v1/room-types/availability?checkin={tu:yyyy-MM-dd}&checkout={den:yyyy-MM-dd}&guests=1"), HttpStatusCode.OK);
            return ds.FirstOrDefault(x => x.MaLoai == maLoai)?.SoPhongTrong ?? 0;
        }

        Assert.Equal(0, await TonAsync(d.AddDays(1), d.AddDays(2)));
        Assert.Equal(0, await TonAsync(d.AddDays(-1), d.AddDays(1)));
        Assert.Equal(1, await TonAsync(d.AddDays(2), d.AddDays(3)));
        Assert.Equal(1, await TonAsync(d.AddDays(-1), d));
    }

    [Fact]
    public async Task CN02_BR_04_CN04_BR_06_LoaiPhong_CRUD_VaChanXoaKhiDangDung()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var (maLoai, maPhongs) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D5 CRUD loại", "5201");

        var sua = await DocDataAsync<RoomTypeDto>(await GuiAsync(HttpMethod.Put, $"/api/v1/room-types/{maLoai}", authQuanLy,
            new RoomTypeRequest { TenLoai = "K8D5 CRUD loại (đã sửa)", SoNguoiTieuChuan = 3, DonGia = 650_000m, PhuThu = 120_000m }), HttpStatusCode.OK);
        Assert.Equal(650_000m, sua.DonGia);

        await DocLoiAsync(await GuiAsync(HttpMethod.Delete, $"/api/v1/room-types/{maLoai}", authQuanLy), HttpStatusCode.Conflict, "LOAI_PHONG_DANG_DUOC_SU_DUNG");

        Assert.Equal(HttpStatusCode.NoContent, (await GuiAsync(HttpMethod.Delete, $"/api/v1/rooms/{maPhongs[0]}", authQuanLy)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await GuiAsync(HttpMethod.Delete, $"/api/v1/room-types/{maLoai}", authQuanLy)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/v1/room-types/{maLoai}")).StatusCode);
    }


    [Fact]
    public async Task CN04_BR_09_HoanCocTheoChinhSach_KhongGhiDe_QuanLyBatBuocLyDo_CoNhatKy()
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D5 Ghi đè hủy", "5301", "5302");

        await DocDataAsync<RegisterResultDto>(await DangKyAsync("0394000301"), HttpStatusCode.Created);
        var authKhach = new AuthenticationHeaderValue("Bearer", (await DangNhapDayDuAsync("0394000301", MatKhauKhach)).AccessToken);
        var phieu = await DocDataAsync<BookingDto>(await GuiAsync(HttpMethod.Post, "/api/v1/bookings", authKhach, new CreateBookingRequest
        {
            LoaiDatPhong = "CA_NHAN", NgayDonDuKien = HomNay.AddDays(10), NgayTraDuKien = HomNay.AddDays(11),
            PhongCanDat = new List<BookingRoomRequest> { new() { MaLoai = maLoai, SoLuong = 1 } }
        }), HttpStatusCode.Created);
        await XacNhanCocAsync(authLeTan, phieu.MaPhieuDat);
        var urlHuy = $"/api/v1/bookings/{phieu.MaPhieuDat}/cancel";

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, urlHuy, authQuanLy, new CancelBookingRequest()), HttpStatusCode.BadRequest, "THIEU_LY_DO");

        var huy = await DocDataAsync<CancelBookingResultDto>(await GuiAsync(HttpMethod.Post, urlHuy, authQuanLy,
            new { lyDo = "Khách nhập viện, có giấy xác nhận", ghiDeChinhSach = true, hoanCoc = true }), HttpStatusCode.OK);
        Assert.False(huy.HoanCoc);
        Assert.Equal(0m, huy.SoTienHoan);

        var nhatKy = await DocCsdlAsync(db => db.NhatKyThaoTacs
            .Where(x => x.HanhDong == "HUY_DAT_PHONG" && x.DoiTuongTacDong == phieu.MaPhieuDat).Select(x => x.ChiTiet).SingleAsync());
        Assert.DoesNotContain("ghiDeChinhSach", nhatKy);
        Assert.Contains("Khách nhập viện", nhatKy);
    }

    [Fact]
    public async Task CN02_BR_13_NhanPhong_ThieuCCCD_Tra400_PhongKhongDoi()
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (_, maPhongs) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D5 Thiếu CCCD", "5401");
        var khach = await DocDataAsync<GuestDto>(await GuiAsync(HttpMethod.Post, "/api/v1/guests", authLeTan,
            new GuestRequest { HoTen = "Khách chưa có CCCD", SoDT = "0394000401" }), HttpStatusCode.Created);

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, "/api/v1/check-ins", authLeTan, new WalkInCheckInRequest
        {
            MaKhach = khach.MaKhach,
            NgayTraDuKien = DateOnly.FromDateTime(DateTime.Today).AddDays(1),
            Khach = new List<CheckInGuestInfo> { new() { MaPhong = maPhongs[0], SoNguoi = 1 } }
        }), HttpStatusCode.BadRequest, "THIEU_CCCD");
        Assert.Equal(Domain.Enums.TinhTrangPhong.VC, await DocCsdlAsync(db => db.Phongs.Where(x => x.MaPhong == maPhongs[0]).Select(x => x.TinhTrang).SingleAsync()));
    }

    [Fact]
    public async Task CN02_BR_15_DoiPhong_ChenhLechGia_TrangThaiPhong_FolioTheoPhongMoi()
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (_, phongCu) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D5 Đổi phòng cũ", "5501");
        var loaiMoi = await DocDataAsync<RoomTypeDto>(await GuiAsync(HttpMethod.Post, "/api/v1/room-types", authQuanLy,
            new RoomTypeRequest { TenLoai = "K8D5 Đổi phòng mới", SoNguoiTieuChuan = 2, DonGia = 700_000m, PhuThu = 0m }), HttpStatusCode.Created);
        var phongMoi = await TaoPhongAsync(authQuanLy, "5502", loaiMoi.MaLoai);
        var nhan = await NhanPhongWalkInAsync(authLeTan, await TaoKhachAsync(authLeTan, "0394000501"), phongCu[0], 1);

        var doi = await DocDataAsync<ChangeRoomResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/stays/{nhan.MaPhieuNhan}/{phongCu[0]}/change-room", authLeTan,
            new ChangeRoomRequest { MaPhongMoi = phongMoi, GhiChu = "Khách xin nâng hạng" }), HttpStatusCode.OK);
        Assert.Equal(200_000m, doi.ChenhLechGia);
        Assert.Equal("VD", doi.TinhTrangPhongCu);
        Assert.Equal("OC", doi.TinhTrangPhongMoi);

        var folio = await DocDataAsync<FolioDto>(await GuiAsync(HttpMethod.Get, $"/api/v1/stays/{nhan.MaPhieuNhan}/{phongMoi}/folio", authLeTan), HttpStatusCode.OK);
        Assert.Equal(700_000m, folio.TongHopFolio.TienPhong);
    }


    [Fact]
    public async Task CN04_BR_13_XuatPdf_ChiKhiDaThanhToanDu_KiemTaiApi()
    {
        var (authQuanLy, authLeTan, authKeToan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"), await DangNhapAsync("letan"));
        var (_, maPhongs) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D5 Xuất PDF", "5601");
        var nhan = await NhanPhongWalkInAsync(authLeTan, await TaoKhachAsync(authLeTan, "0394000601"), maPhongs[0], 1);
        var maHD = (await DocDataAsync<CheckOutResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/stays/{nhan.MaPhieuNhan}/{maPhongs[0]}/check-out", authLeTan,
            new CheckOutRequest()), HttpStatusCode.OK)).MaHoaDon!;
        var url = $"/api/v1/invoices/{maHD}/export";

        await DocLoiAsync(await GuiAsync(HttpMethod.Get, url, authKeToan), HttpStatusCode.Conflict, "HOA_DON_CHUA_THANH_TOAN_DU");

        await DocDataAsync<InvoiceDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/invoices/{maHD}/payments", authKeToan,
            new PaymentRequest { HinhThucThanhToan = "TIEN_MAT", SoTien = 500_000m }), HttpStatusCode.Created);
        var pdf = await GuiAsync(HttpMethod.Get, url, authKeToan);
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..4]));
    }

    [Fact]
    public async Task CN04_BR_21_TienTeLaSoNguyen_TrongJson()
    {
        var authLeTan = await DangNhapAsync("letan");
        var maHD = await DocCsdlAsync(db => db.HoaDons.Select(x => x.MaHD).FirstAsync());
        var json = await (await GuiAsync(HttpMethod.Get, $"/api/v1/invoices/{maHD}", authLeTan)).Content.ReadFromJsonAsync<JsonElement>();
        var data = json.GetProperty("data");

        var truongTien = new[] { "tienPhong", "tienDV", "phuThu", "tienDaCoc", "tongTien", "daThanhToan", "conNo" };
        foreach (var t in truongTien)
        {
            var raw = data.GetProperty(t).GetRawText();
            Assert.True(data.GetProperty(t).ValueKind == JsonValueKind.Number && !raw.Contains('.'), $"{t} = {raw}");
        }
        foreach (var dong in data.GetProperty("chiTietHoaDon").EnumerateArray())
            Assert.DoesNotContain('.', dong.GetProperty("thanhTien").GetRawText());
    }


    [Theory]
    [InlineData("Đỗ Thị Hương")]
    [InlineData("0905123456")]
    [InlineData("079092000123")]
    public async Task CN04_BR_14_TimKhach_TheoTen_SoDT_CCCD(string tuKhoa)
    {
        var auth = await DangNhapAsync("letan");
        var ds = await DocDataAsync<List<GuestDto>>(await GuiAsync(HttpMethod.Get, $"/api/v1/guests?q={Uri.EscapeDataString(tuKhoa)}", auth), HttpStatusCode.OK);
        Assert.Contains(ds, x => x.MaKhach == "KH01");
    }

    [Fact]
    public async Task CN04_BR_15_KhachTuSuaHoSo_KhongDuocSuaCCCD()
    {
        await DocDataAsync<RegisterResultDto>(await DangKyAsync("0394000701"), HttpStatusCode.Created);
        var auth = new AuthenticationHeaderValue("Bearer", (await DangNhapDayDuAsync("0394000701", MatKhauKhach)).AccessToken);

        await DocLoiAsync(await GuiAsync(HttpMethod.Put, "/api/v1/users/me", auth,
            new { hoTen = "Khách K8D5", soDT = "0394000701", cccd = "079299999999" }), HttpStatusCode.BadRequest, "KHONG_DUOC_SUA_CCCD");
        Assert.Null(await DocCsdlAsync(db => db.Khachs.Where(x => x.SoDT == "0394000701").Select(x => x.CCCD).SingleAsync()));
    }


    [Fact]
    public async Task CN04_BR_19_Chatbot_KhopTuKhoa_VaCauMacDinh()
    {
        var khop = await DocDataAsync<ChatbotAskResponse>(await Client.PostAsJsonAsync("/api/v1/chatbot/ask", new ChatbotAskRequest { CauHoi = "Cho hỏi GIỜ NHẬN PHÒNG là mấy giờ?" }), HttpStatusCode.OK);
        var faq = await DocCsdlAsync(db => db.CauHoiThuongGaps.Where(x => x.TuKhoa.Contains("gio nhan phong")).Select(x => x.CauTraLoi).SingleAsync());
        Assert.Equal(faq, khop.CauTraLoi);

        var macDinh = await DocDataAsync<ChatbotAskResponse>(await Client.PostAsJsonAsync("/api/v1/chatbot/ask", new ChatbotAskRequest { CauHoi = "zzz qqq xyz" }), HttpStatusCode.OK);
        Assert.Contains("liên hệ", macDinh.CauTraLoi);
    }
}
