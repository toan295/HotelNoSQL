using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Facilities;
using HotelNoSQL.Api.DTOs.Guests;
using HotelNoSQL.Api.DTOs.Promotions;
using HotelNoSQL.Api.DTOs.Rooms;

namespace HotelNoSQL.Api.IntegrationTests.Contract;

[Collection(IntegrationTestCollection.Name)]
public class InputBoundaryAndDeferredBranchTests
{
    private readonly HttpClient _client;

    public InputBoundaryAndDeferredBranchTests(IntegrationTestFixture fixture)
    {
        _client = fixture.Client;
    }

    private async Task<AuthenticationHeaderValue> DangNhapAsync(string tenDangNhap)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            TenDangNhap = tenDangNhap,
            MatKhau = "Demo@123"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResultDto>>();
        return new AuthenticationHeaderValue("Bearer", body!.Data!.AccessToken);
    }

    private async Task<HttpResponseMessage> GuiAsync(HttpMethod method, string url, AuthenticationHeaderValue auth, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null)
            request.Content = body is string json
                ? new StringContent(json, Encoding.UTF8, "application/json")
                : JsonContent.Create(body);
        request.Headers.Authorization = auth;
        return await _client.SendAsync(request);
    }

    private static string Chuoi(int doDai) => new('A', doDai);


    public static IEnumerable<object[]> DuLieuVuotDoDaiCot()
    {
        yield return new object[] { "letan", "POST", "/api/v1/guests", $"{{\"hoTen\":\"{Chuoi(101)}\",\"soDT\":\"0396000901\"}}", "hoTen" };
        yield return new object[] { "letan", "POST", "/api/v1/guests", $"{{\"hoTen\":\"CCCD dai\",\"soDT\":\"0396000902\",\"cccd\":\"{new string('1', 21)}\"}}", "cccd" };
        yield return new object[] { "letan", "POST", "/api/v1/guests", $"{{\"hoTen\":\"Dia chi dai\",\"soDT\":\"0396000903\",\"diaChi\":\"{Chuoi(256)}\"}}", "diaChi" };
        yield return new object[] { "letan", "PUT", "/api/v1/guests/KH01", $"{{\"hoTen\":\"{Chuoi(101)}\",\"soDT\":\"0905123456\"}}", "hoTen" };
        yield return new object[] { "0912345678", "PUT", "/api/v1/users/me", $"{{\"hoTen\":\"{Chuoi(101)}\",\"soDT\":\"0912345678\"}}", "hoTen" };
        yield return new object[] { "quanly", "POST", "/api/v1/room-types", $"{{\"tenLoai\":\"{Chuoi(51)}\",\"soNguoiTieuChuan\":2,\"donGia\":100000,\"phuThu\":0}}", "tenLoai" };
        yield return new object[] { "quanly", "POST", "/api/v1/services", $"{{\"tenDV\":\"{Chuoi(101)}\",\"giaDV\":1000,\"donViTinh\":\"Lan\"}}", "tenDV" };
        yield return new object[] { "quanly", "POST", "/api/v1/services", $"{{\"tenDV\":\"DV don vi dai\",\"giaDV\":1000,\"donViTinh\":\"{Chuoi(21)}\"}}", "donViTinh" };
        yield return new object[] { "quanly", "POST", "/api/v1/promotions", $"{{\"tenKM\":\"{Chuoi(101)}\",\"loaiKM\":\"QUA_TANG\",\"ngayBatDau\":\"2027-06-01\",\"ngayKetThuc\":\"2027-06-30\"}}", "tenKM" };
        yield return new object[] { "quanly", "POST", "/api/v1/promotions", $"{{\"tenKM\":\"KM dieu kien dai\",\"loaiKM\":\"QUA_TANG\",\"ngayBatDau\":\"2027-06-01\",\"ngayKetThuc\":\"2027-06-30\",\"dieuKien\":\"{Chuoi(256)}\"}}", "dieuKien" };
        yield return new object[] { "quanly", "POST", "/api/v1/rooms/P102/facilities", $"{{\"ten\":\"{Chuoi(101)}\",\"soLuong\":1,\"tinhTrang\":\"TOT\"}}", "ten" };
        yield return new object[] { "quanly", "POST", "/api/v1/roles", $"{{\"tenVaiTro\":\"VT_7B_MOTA_DAI\",\"moTa\":\"{Chuoi(256)}\",\"maQuyen\":[]}}", "moTa" };
        yield return new object[] { "quanly", "POST", "/api/v1/rooms", "{\"tenPhong\":\"9980000001\",\"tang\":9,\"maLoai\":\"LP01\"}", "tenPhong" };
        yield return new object[] { "quanly", "POST", "/api/v1/rooms", "{\"tenPhong\":\"99800000011\",\"tang\":9,\"maLoai\":\"LP01\"}", "tenPhong" };
    }

    [Theory]
    [MemberData(nameof(DuLieuVuotDoDaiCot))]
    public async Task DuLieuVuotDoDaiCot_Tra400CoField_KhongPhai409Hay500(string tenDangNhap, string method, string url, string json, string truongLoi)
    {
        var auth = await DangNhapAsync(tenDangNhap);
        var response = await GuiAsync(new HttpMethod(method), url, auth, json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("DU_LIEU_KHONG_HOP_LE", body!.Error.Code);
        Assert.Contains(truongLoi, body.Error.Field ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Guest_HoTenDung100KyTu_BienHopLe_Tra201()
    {
        var auth = await DangNhapAsync("letan");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/guests", auth, new GuestRequest
        {
            HoTen = Chuoi(100),
            SoDT = "0396000905",
            CCCD = new string('2', 20),
            DiaChi = Chuoi(255)
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Room_TenPhong9KyTu_BienHopLe_Tra201()
    {
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/rooms", auth, new RoomRequest { TenPhong = "998000009", Tang = 9, MaLoai = "LP01" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<RoomDto>>();
        Assert.Equal("P998000009", body!.Data!.MaPhong);
    }


    private static readonly DateOnly NgayXa = DateOnly.FromDateTime(DateTime.Now).AddDays(200);

    private static PromotionRequest KhuyenMai(string ten, string loai, decimal? giaTri = null, decimal? phanTram = null, int? soLuong = null) => new()
    {
        TenKM = ten,
        LoaiKM = loai,
        GiaTri = giaTri,
        PhanTramKM = phanTram,
        SoLuongGioiHan = soLuong,
        NgayBatDau = NgayXa,
        NgayKetThuc = NgayXa.AddDays(10)
    };

    public static IEnumerable<object[]> KhuyenMaiKhongHopLe()
    {
        yield return new object[] { "TenRong", KhuyenMai("   ", "QUA_TANG"), "THIEU_TEN_KHUYEN_MAI", "tenKM" };
        yield return new object[] { "SoTienCoDinhAm", KhuyenMai("KM 7b tiền âm", "SO_TIEN_CO_DINH", giaTri: -50000m), "GIA_TRI_KHUYEN_MAI_KHONG_HOP_LE", "giaTri" };
        yield return new object[] { "SoTienCoDinhBang0", KhuyenMai("KM 7b tiền 0", "SO_TIEN_CO_DINH", giaTri: 0m), "GIA_TRI_KHUYEN_MAI_KHONG_HOP_LE", "giaTri" };
        yield return new object[] { "PhanTramVuot100", KhuyenMai("KM 7b 150%", "PHAN_TRAM", giaTri: 150m, phanTram: 150m), "GIA_TRI_KHUYEN_MAI_KHONG_HOP_LE", "phanTramKM" };
        yield return new object[] { "PhanTramAm", KhuyenMai("KM 7b -5%", "PHAN_TRAM", giaTri: -5m, phanTram: -5m), "GIA_TRI_KHUYEN_MAI_KHONG_HOP_LE", "phanTramKM" };
        yield return new object[] { "GiaTriPhanTramVuot100KhongCoPhanTramKM", KhuyenMai("KM 7b giá trị 120", "PHAN_TRAM", giaTri: 120m), "GIA_TRI_KHUYEN_MAI_KHONG_HOP_LE", "giaTri" };
        yield return new object[] { "SoLuongGioiHanAm", KhuyenMai("KM 7b SL âm", "QUA_TANG", soLuong: -1), "SO_LUONG_GIOI_HAN_KHONG_HOP_LE", "soLuongGioiHan" };
        yield return new object[] { "SoLuongGioiHanBang0", KhuyenMai("KM 7b SL 0", "QUA_TANG", soLuong: 0), "SO_LUONG_GIOI_HAN_KHONG_HOP_LE", "soLuongGioiHan" };
    }

    [Theory]
    [MemberData(nameof(KhuyenMaiKhongHopLe))]
    public async Task Promotion_Create_GiaTriKhongHopLe_Tra400(string truongHop, PromotionRequest request, string maLoi, string truongLoi)
    {
        _ = truongHop;
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/promotions", auth, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal(maLoi, body!.Error.Code);
        Assert.Equal(truongLoi, body.Error.Field);
    }

    [Fact]
    public async Task Promotion_Update_SoTienCoDinhAm_Tra400VaKhongGhiDe()
    {
        var auth = await DangNhapAsync("quanly");
        var tao = await GuiAsync(HttpMethod.Post, "/api/v1/promotions", auth, KhuyenMai("KM 7b sẽ bị sửa sai", "SO_TIEN_CO_DINH", giaTri: 100000m));
        Assert.Equal(HttpStatusCode.Created, tao.StatusCode);
        var maKM = (await tao.Content.ReadFromJsonAsync<ApiResponse<PromotionDto>>())!.Data!.MaKM;

        var response = await GuiAsync(HttpMethod.Put, $"/api/v1/promotions/{maKM}", auth, KhuyenMai("KM 7b sẽ bị sửa sai", "SO_TIEN_CO_DINH", giaTri: -100000m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("GIA_TRI_KHUYEN_MAI_KHONG_HOP_LE", body!.Error.Code);

        var tatCa = await GuiAsync(HttpMethod.Get, "/api/v1/promotions", auth);
        var km = (await tatCa.Content.ReadFromJsonAsync<ApiResponse<List<PromotionDto>>>())!.Data!.Single(x => x.MaKM == maKM);
        Assert.Equal(100000m, km.GiaTri);
    }

    [Fact]
    public async Task Promotion_Create_PhanTramDung100_BienHopLe_Tra201()
    {
        var auth = await DangNhapAsync("quanly");
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/promotions", auth, KhuyenMai("KM 7b 100%", "PHAN_TRAM", giaTri: 100m, phanTram: 100m, soLuong: 1));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Promotion_Update_KhongPhaiQuanLy_Tra403()
    {
        var auth = await DangNhapAsync("letan");
        var response = await GuiAsync(HttpMethod.Put, "/api/v1/promotions/KM01", auth, KhuyenMai("Kế toán không được sửa", "QUA_TANG"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }


    private async Task<string> TaoPhongRiengAsync(AuthenticationHeaderValue authQuanLy, string tenPhong)
    {
        var response = await GuiAsync(HttpMethod.Post, "/api/v1/rooms", authQuanLy, new RoomRequest { TenPhong = tenPhong, Tang = 9, MaLoai = "LP01" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<RoomDto>>())!.Data!.MaPhong;
    }

    private async Task<bool> PhongConTonTaiAsync(AuthenticationHeaderValue auth, string maPhong)
    {
        var response = await GuiAsync(HttpMethod.Get, "/api/v1/rooms", auth);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<RoomDto>>>();
        return body!.Data!.Any(x => x.MaPhong == maPhong);
    }

    [Fact]
    public async Task DeleteRoom_ConCoSoVatChat_Tra409_XoaCsvcXongThiXoaDuoc()
    {
        var auth = await DangNhapAsync("quanly");
        var maPhong = await TaoPhongRiengAsync(auth, "998001");

        var taoCsvc = await GuiAsync(HttpMethod.Post, $"/api/v1/rooms/{maPhong}/facilities", auth,
            new FacilityRequest { Ten = "Tivi phòng 998001", SoLuong = 1, TinhTrang = "TOT" });
        Assert.Equal(HttpStatusCode.Created, taoCsvc.StatusCode);
        var maSo = (await taoCsvc.Content.ReadFromJsonAsync<ApiResponse<FacilityDto>>())!.Data!.MaSo;

        var xoaLan1 = await GuiAsync(HttpMethod.Delete, $"/api/v1/rooms/{maPhong}", auth);
        Assert.Equal(HttpStatusCode.Conflict, xoaLan1.StatusCode);
        var loi = await xoaLan1.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("PHONG_DANG_DUOC_SU_DUNG", loi!.Error.Code);
        Assert.True(await PhongConTonTaiAsync(auth, maPhong));

        Assert.Equal(HttpStatusCode.NoContent, (await GuiAsync(HttpMethod.Delete, $"/api/v1/facilities/{maSo}", auth)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await GuiAsync(HttpMethod.Delete, $"/api/v1/rooms/{maPhong}", auth)).StatusCode);
        Assert.False(await PhongConTonTaiAsync(auth, maPhong));
    }

    [Fact]
    public async Task DeleteRoom_DangCoKhachLuuTru_Tra409()
    {
        var authQuanLy = await DangNhapAsync("quanly");
        var authLeTan = await DangNhapAsync("letan");
        var maPhong = await TaoPhongRiengAsync(authQuanLy, "998002");

        var taoKhach = await GuiAsync(HttpMethod.Post, "/api/v1/guests", authLeTan, new GuestRequest
        {
            HoTen = "Khách ở phòng 998002 (Khối 7b)",
            SoDT = "0396000950",
            CCCD = "079200000950"
        });
        Assert.Equal(HttpStatusCode.Created, taoKhach.StatusCode);
        var maKhach = (await taoKhach.Content.ReadFromJsonAsync<ApiResponse<GuestDto>>())!.Data!.MaKhach;

        var nhanPhong = await GuiAsync(HttpMethod.Post, "/api/v1/check-ins", authLeTan, new WalkInCheckInRequest
        {
            MaKhach = maKhach,
            NgayTraDuKien = DateOnly.FromDateTime(DateTime.Today).AddDays(1),
            Khach = new List<CheckInGuestInfo> { new() { MaPhong = maPhong, SoNguoi = 1 } }
        });
        Assert.Equal(HttpStatusCode.Created, nhanPhong.StatusCode);

        var xoa = await GuiAsync(HttpMethod.Delete, $"/api/v1/rooms/{maPhong}", authQuanLy);

        Assert.Equal(HttpStatusCode.Conflict, xoa.StatusCode);
        var loi = await xoa.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("PHONG_DANG_DUOC_SU_DUNG", loi!.Error.Code);
        Assert.True(await PhongConTonTaiAsync(authQuanLy, maPhong));
    }
}
