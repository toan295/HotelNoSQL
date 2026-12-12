using System.Net;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Promotions;
using HotelNoSQL.Api.DTOs.Rooms;
using HotelNoSQL.Api.DTOs.Services;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class BusinessRuleTests : SystemTestBase
{
    public BusinessRuleTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }


    [Fact]
    public async Task PhieuDat_XacNhanCocHaiLan_LanHaiTra409()
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D2 STATE-01", "7001");
        var maKhach = await TaoKhachAsync(authLeTan, "0397000101");
        var phieu = await TaoPhieuDatAsync(authLeTan, maKhach, maLoai, 1, HomNay.AddDays(60), HomNay.AddDays(61));
        Assert.Equal("CHO_XAC_NHAN", phieu.TrangThai);

        Assert.Equal("DA_XAC_NHAN", (await XacNhanCocAsync(authLeTan, phieu.MaPhieuDat)).TrangThai);
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/confirm-deposit", authLeTan),
            HttpStatusCode.Conflict, "TRANG_THAI_KHONG_HOP_LE");
    }

    [Fact]
    public async Task PhieuDat_ChuaXacNhanCoc_NhanPhongTra409()
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D2 STATE-02", "7002");
        var maKhach = await TaoKhachAsync(authLeTan, "0397000102");
        var phieu = await TaoPhieuDatAsync(authLeTan, maKhach, maLoai, 1, HomNay, HomNay.AddDays(1));

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/check-in", authLeTan,
            YeuCauNhanPhong(1, phieu.PhongDaGiu.Single().MaPhong)), HttpStatusCode.Conflict, "CHUA_XAC_NHAN_COC");
    }

    [Fact]
    public async Task PhieuDat_DaHuy_LaTrangThaiKetThuc()
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D2 STATE-03", "7003");
        var maKhach = await TaoKhachAsync(authLeTan, "0397000103");
        var phieu = await TaoPhieuDatDaXacNhanAsync(authLeTan, maKhach, maLoai, 1);
        var maPhong = phieu.PhongDaGiu.Single().MaPhong;

        var huy = await DocDataAsync<CancelBookingResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/cancel", authLeTan, new CancelBookingRequest()), HttpStatusCode.OK);
        Assert.Equal("DA_HUY", huy.TrangThai);

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/confirm-deposit", authLeTan), HttpStatusCode.Conflict, "TRANG_THAI_KHONG_HOP_LE");
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/check-in", authLeTan, YeuCauNhanPhong(1, maPhong)), HttpStatusCode.Conflict, "TRANG_THAI_KHONG_HOP_LE");
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/cancel", authLeTan, new CancelBookingRequest()), HttpStatusCode.Conflict, "TRANG_THAI_KHONG_HOP_LE");
    }

    [Fact]
    public async Task PhieuDat_NhanPhongMotPhan_VanDaXacNhan_NhungKhongTheHuy()
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D2 STATE-04", "7004", "7005");
        var maKhach = await TaoKhachAsync(authLeTan, "0397000104");
        var phieu = await TaoPhieuDatDaXacNhanAsync(authLeTan, maKhach, maLoai, 2);

        var nhan = await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/check-in", authLeTan,
            YeuCauNhanPhong(1, phieu.PhongDaGiu[0].MaPhong)), HttpStatusCode.Created);
        Assert.Equal("DA_XAC_NHAN", nhan.TrangThaiPhieuDat);

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/cancel", authLeTan, new CancelBookingRequest()),
            HttpStatusCode.Conflict, "KHONG_THE_HUY_DA_NHAN_PHONG");

        var nhanNot = await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/check-in", authLeTan,
            YeuCauNhanPhong(1, phieu.PhongDaGiu[1].MaPhong)), HttpStatusCode.Created);
        Assert.Equal("DA_NHAN_PHONG", nhanNot.TrangThaiPhieuDat);
        Assert.Equal(nhan.MaPhieuNhan, nhanNot.MaPhieuNhan);
    }

    [Fact]
    public async Task PhieuDat_Huy_GiaiPhongPhongVaTraLuotKhuyenMai()
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D2 STATE-05", "7006");
        var maKhachA = await TaoKhachAsync(authLeTan, "0397000105");
        var maKhachB = await TaoKhachAsync(authLeTan, "0397000106");
        var km = await TaoKhuyenMaiAsync(authQuanLy, "K8D2 KM 1 lượt", "SO_TIEN_CO_DINH", 50_000m, soLuongGioiHan: 1);

        var phieuA = await TaoPhieuDatAsync(authLeTan, maKhachA, maLoai, 1, HomNay.AddDays(70), HomNay.AddDays(72), km.MaKM);
        await XacNhanCocAsync(authLeTan, phieuA.MaPhieuDat);

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, "/api/v1/bookings", authLeTan, new CreateBookingRequest
        {
            LoaiDatPhong = "CA_NHAN", MaKhach = maKhachB, NgayDonDuKien = HomNay.AddDays(70), NgayTraDuKien = HomNay.AddDays(72),
            PhongCanDat = new List<BookingRoomRequest> { new() { MaLoai = maLoai, SoLuong = 1 } }
        }), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");

        await DocDataAsync<CancelBookingResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieuA.MaPhieuDat}/cancel", authLeTan, new CancelBookingRequest()), HttpStatusCode.OK);

        var phieuB = await TaoPhieuDatAsync(authLeTan, maKhachB, maLoai, 1, HomNay.AddDays(70), HomNay.AddDays(72), km.MaKM);
        Assert.Equal(50_000m, phieuB.TongKhuyenMai);
        Assert.Equal(1, await DocCsdlAsync(db => db.KhuyenMais.Where(x => x.MaKM == km.MaKM).Select(x => x.SoLuongDaSuDung).SingleAsync()));
    }


    private static readonly Dictionary<string, string[]> ChuyenHopLe = new()
    {
        ["VC"] = new[] { "VI", "VD", "OOO" },
        ["VD"] = new[] { "VC", "OOO" },
        ["VI"] = new[] { "VD", "OOO" },
        ["OOO"] = new[] { "VD", "VC" }
    };

    public static IEnumerable<object[]> MaTranChuyenTrangThaiPhongTrong()
    {
        var i = 0;
        foreach (var tu in ChuyenHopLe.Keys)
            foreach (var den in new[] { "VC", "VD", "VI", "OC", "OD", "OOO" })
                yield return new object[] { i++, tu, den, ChuyenHopLe[tu].Contains(den) };
    }


    [Theory]
    [InlineData(0, -1, false)]
    [InlineData(1, 0, false)]
    [InlineData(2, 1, true)]
    public async Task DatPhong_SoDem_Bien(int stt, int soDem, bool hopLe)
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, $"K8D2 BVA-01 {stt}", $"730{stt}");
        var maKhach = await TaoKhachAsync(authLeTan, $"039700030{stt}");
        var ngayDon = HomNay.AddDays(80);

        var response = await GuiAsync(HttpMethod.Post, "/api/v1/bookings", authLeTan, new CreateBookingRequest
        {
            LoaiDatPhong = "CA_NHAN", MaKhach = maKhach, NgayDonDuKien = ngayDon, NgayTraDuKien = ngayDon.AddDays(soDem),
            PhongCanDat = new List<BookingRoomRequest> { new() { MaLoai = maLoai, SoLuong = 1 } }
        });

        if (hopLe)
            Assert.Equal(500_000m * soDem, (await DocDataAsync<BookingDto>(response, HttpStatusCode.Created)).TongTienDuKien);
        else
            await DocLoiAsync(response, HttpStatusCode.BadRequest, "KHOANG_NGAY_KHONG_HOP_LE");
    }

    [Theory]
    [InlineData(0, -1, false)]
    [InlineData(1, 0, true)]
    public async Task DatPhong_NgayDon_Bien(int stt, int lechNgay, bool hopLe)
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, $"K8D2 BVA-02 {stt}", $"731{stt}");
        var maKhach = await TaoKhachAsync(authLeTan, $"039700031{stt}");

        var response = await GuiAsync(HttpMethod.Post, "/api/v1/bookings", authLeTan, new CreateBookingRequest
        {
            LoaiDatPhong = "CA_NHAN", MaKhach = maKhach, NgayDonDuKien = HomNay.AddDays(lechNgay), NgayTraDuKien = HomNay.AddDays(lechNgay + 2),
            PhongCanDat = new List<BookingRoomRequest> { new() { MaLoai = maLoai, SoLuong = 1 } }
        });

        if (hopLe)
            await DocDataAsync<BookingDto>(response, HttpStatusCode.Created);
        else
            await DocLoiAsync(response, HttpStatusCode.BadRequest, "NGAY_DON_KHONG_HOP_LE");
    }

    [Fact]
    public async Task NhanPhong_TruocNgayDon_Tra409()
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D2 BVA-03", "7320");
        var maKhach = await TaoKhachAsync(authLeTan, "0397000320");
        var phieu = await TaoPhieuDatAsync(authLeTan, maKhach, maLoai, 1, HomNay.AddDays(1), HomNay.AddDays(2));
        await XacNhanCocAsync(authLeTan, phieu.MaPhieuDat);

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/check-in", authLeTan,
            YeuCauNhanPhong(1, phieu.PhongDaGiu.Single().MaPhong)), HttpStatusCode.Conflict, "CHUA_DEN_NGAY_NHAN");
    }

    [Theory]
    [InlineData(29, true, false)]
    [InlineData(30, true, true)]
    [InlineData(31, true, true)]
    [InlineData(31, false, true)]
    public async Task HuyPhieu_ChinhSachHoanCoc_Moc30Ngay(int soNgayConLai, bool daXacNhanCoc, bool mongDoiHoanCoc)
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var hauTo = $"{soNgayConLai}{(daXacNhanCoc ? 1 : 0)}";
        var (maLoai, _) = await TaoLoaiPhongRiengAsync(authQuanLy, $"K8D2 CANCEL {hauTo}", $"74{hauTo}");
        var maKhach = await TaoKhachAsync(authLeTan, $"0397004{hauTo}");
        var phieu = await TaoPhieuDatAsync(authLeTan, maKhach, maLoai, 1, HomNay.AddDays(soNgayConLai), HomNay.AddDays(soNgayConLai + 1));
        if (daXacNhanCoc)
            await XacNhanCocAsync(authLeTan, phieu.MaPhieuDat);

        var huy = await DocDataAsync<CancelBookingResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/cancel", authLeTan, new CancelBookingRequest()), HttpStatusCode.OK);

        Assert.Equal(soNgayConLai, huy.SoNgayConLai);
        Assert.Equal(mongDoiHoanCoc && daXacNhanCoc, huy.HoanCoc);
        Assert.Equal(mongDoiHoanCoc && daXacNhanCoc ? phieu.TienCoc : 0m, huy.SoTienHoan);
        Assert.Equal(250_000m, phieu.TienCoc);
    }

    [Fact]
    public async Task ThanhToan_BienSoConNo()
    {
        var (authQuanLy, authLeTan, authKeToan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"), await DangNhapAsync("letan"));
        var (_, maPhongs) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D2 PAY-BVA", "7501");
        var nhan = await NhanPhongWalkInAsync(authLeTan, await TaoKhachAsync(authLeTan, "0397000501"), maPhongs[0], 2);
        var tra = await DocDataAsync<CheckOutResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/stays/{nhan.MaPhieuNhan}/{maPhongs[0]}/check-out", authLeTan, new CheckOutRequest()), HttpStatusCode.OK);
        var maHD = tra.MaHoaDon!;

        Task<HttpResponseMessage> Tra(decimal soTien) =>
            GuiAsync(HttpMethod.Post, $"/api/v1/invoices/{maHD}/payments", authKeToan, new PaymentRequest { HinhThucThanhToan = "TIEN_MAT", SoTien = soTien });

        await DocLoiAsync(await Tra(0m), HttpStatusCode.BadRequest, "SO_TIEN_KHONG_HOP_LE");
        await DocLoiAsync(await Tra(500_001m), HttpStatusCode.BadRequest, "SO_TIEN_VUOT_QUA_CON_NO");

        var motPhan = await DocDataAsync<InvoiceDto>(await Tra(200_000m), HttpStatusCode.Created);
        Assert.Equal("THANH_TOAN_MOT_PHAN", motPhan.TrangThaiThanhToan);
        Assert.Equal(300_000m, motPhan.ConNo);

        var du = await DocDataAsync<InvoiceDto>(await Tra(300_000m), HttpStatusCode.Created);
        Assert.Equal("DA_THANH_TOAN", du.TrangThaiThanhToan);
        Assert.Equal(0m, du.ConNo);
        Assert.Equal(500_000m, du.DaThanhToan);

        await DocLoiAsync(await Tra(1m), HttpStatusCode.Conflict, "HOA_DON_DA_THANH_TOAN_DU");
    }


    public static IEnumerable<object?[]> BangQuyetDinhTinhTien() => new List<object?[]>
    {
        new object?[] { 1, false, null,              null,      2, false, 0,   500_000m,       0m,       0m,       0m,   500_000m },
        new object?[] { 2, false, null,              null,      3, true,  0,   500_000m, 600_000m,       0m,       0m, 1_100_000m },
        new object?[] { 3, true,  "SO_TIEN_CO_DINH", 50_000m,   2, false, 0,   500_000m,       0m,       0m, 250_000m,   200_000m },
        new object?[] { 4, true,  "PHAN_TRAM",       10m,       3, true,  2,   500_000m, 600_000m,  60_000m, 250_000m,   860_000m },
        new object?[] { 5, true,  "SO_TIEN_CO_DINH", 900_000m,  2, false, 0,   500_000m,       0m,       0m, 250_000m,         0m },
    };

    [Theory]
    [MemberData(nameof(BangQuyetDinhTinhTien))]
    public async Task HoaDon_BangQuyetDinhTinhTien(int stt, bool datTruoc, string? loaiKM, decimal? giaTriKM, int soNguoi, bool treGio, int soLanDichVu,
        decimal tienPhong, decimal phuThu, decimal tienDV, decimal tienCoc, decimal tongPhaiThu)
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (maLoai, maPhongs) = await TaoLoaiPhongRiengAsync(authQuanLy, $"K8D2 DT {stt}", $"760{stt}");
        var maKhach = await TaoKhachAsync(authLeTan, $"039700060{stt}");

        string maPhieuNhan, maPhong;
        if (datTruoc)
        {
            string? maKM = null;
            if (loaiKM is not null)
                maKM = (await TaoKhuyenMaiAsync(authQuanLy, $"K8D2 DT KM {stt}", loaiKM, giaTriKM!.Value)).MaKM;
            var phieu = await TaoPhieuDatDaXacNhanAsync(authLeTan, maKhach, maLoai, 1, maKM);
            maPhong = phieu.PhongDaGiu.Single().MaPhong;
            maPhieuNhan = (await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/check-in", authLeTan,
                YeuCauNhanPhong(soNguoi, maPhong)), HttpStatusCode.Created)).MaPhieuNhan;
        }
        else
        {
            maPhong = maPhongs.Single();
            maPhieuNhan = (await NhanPhongWalkInAsync(authLeTan, maKhach, maPhong, soNguoi)).MaPhieuNhan;
        }

        if (soLanDichVu > 0)
        {
            var dv = await DocDataAsync<ServiceDto>(await GuiAsync(HttpMethod.Post, "/api/v1/services", authQuanLy,
                new ServiceRequest { TenDV = $"K8D2 DV {stt}", GiaDV = 30_000m, DonViTinh = "Lần" }), HttpStatusCode.Created);
            await DocDataAsync<object>(await GuiAsync(HttpMethod.Post, $"/api/v1/stays/{maPhieuNhan}/{maPhong}/services", authLeTan,
                new AddStayServiceRequest { MaDV = dv.MaDV, SoLuong = soLanDichVu }), HttpStatusCode.Created);
        }

        var tra = await DocDataAsync<CheckOutResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/stays/{maPhieuNhan}/{maPhong}/check-out", authLeTan,
            new CheckOutRequest { ApDungPhuThuTreGio = treGio }), HttpStatusCode.OK);
        var hoaDon = await DocDataAsync<InvoiceDto>(await GuiAsync(HttpMethod.Get, $"/api/v1/invoices/{tra.MaHoaDon}", authLeTan), HttpStatusCode.OK);

        Assert.Equal(tienPhong, hoaDon.TienPhong);
        Assert.Equal(phuThu, hoaDon.PhuThu);
        Assert.Equal(tienDV, hoaDon.TienDV);
        var cocApDung = stt == 5 ? 0m : tienCoc;
        Assert.Equal(cocApDung, hoaDon.TienDaCoc);
        Assert.Equal(tongPhaiThu, hoaDon.TongTien);
        Assert.Equal(tongPhaiThu, hoaDon.ConNo);
        Assert.Equal(tongPhaiThu == 0 ? "DA_THANH_TOAN" : "CHUA_THANH_TOAN", hoaDon.TrangThaiThanhToan);
        Assert.Equal(Math.Max(0, hoaDon.ChiTietHoaDon.Sum(x => x.ThanhTien) - tienCoc), hoaDon.TongTien);
    }


    [Fact]
    public async Task Folio_KhachWalkInCoTaiKhoan_XemDuocCuaChinhMinh_KhachKhacBi403()
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        const string soDT = "0397000701", matKhau = "MatKhauK8@2026";
        var dangKy = await DocDataAsync<RegisterResultDto>(await Client.PostAsync("/api/v1/auth/register",
            System.Net.Http.Json.JsonContent.Create(new RegisterRequest { HoTen = "Khách walk-in có tài khoản", SoDT = soDT, Email = $"{soDT}@test.example.com", MatKhau = matKhau })), HttpStatusCode.Created);

        var (_, maPhongs) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D2 FOLIO-AUTH", "7701");
        var nhan = await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, "/api/v1/check-ins", authLeTan, new WalkInCheckInRequest
        {
            MaKhach = dangKy.MaKhach,
            NgayTraDuKien = DateOnly.FromDateTime(DateTime.Today).AddDays(1),
            Khach = new List<CheckInGuestInfo> { new() { MaPhong = maPhongs[0], SoNguoi = 1, CCCD = "079200000701" } }
        }), HttpStatusCode.Created);
        var urlFolio = $"/api/v1/stays/{nhan.MaPhieuNhan}/{maPhongs[0]}/folio";

        var authChinhChu = await DangNhapAsync(soDT, matKhau);
        var folio = await DocDataAsync<FolioDto>(await GuiAsync(HttpMethod.Get, urlFolio, authChinhChu), HttpStatusCode.OK);
        Assert.Equal(nhan.MaPhieuNhan, folio.MaPhieuNhan);

        var authKhachKhac = await DangNhapAsync("0987654321");
        await DocLoiAsync(await GuiAsync(HttpMethod.Get, urlFolio, authKhachKhac), HttpStatusCode.Forbidden, "KHONG_CO_QUYEN_TRUY_CAP");
    }

    [Fact]
    public async Task DanhSachLuuTru_LuotWalkIn_HienDungKhach()
    {
        var (authQuanLy, authLeTan) = (await DangNhapAsync("quanly"), await DangNhapAsync("letan"));
        var (_, maPhongs) = await TaoLoaiPhongRiengAsync(authQuanLy, "K8D2 STAY-LIST", "7801");
        var maKhach = await TaoKhachAsync(authLeTan, "0397000801");
        await NhanPhongWalkInAsync(authLeTan, maKhach, maPhongs[0], 1);

        var ds = await DocDataAsync<List<StaySummaryDto>>(await GuiAsync(HttpMethod.Get, $"/api/v1/stays?maPhong={maPhongs[0]}", authLeTan), HttpStatusCode.OK);

        var luot = Assert.Single(ds);
        Assert.Null(luot.MaPhieuDat);
        Assert.Equal(maKhach, luot.MaKhach);
        Assert.Equal("Khách Khối 8 0397000801", luot.HoTenKhach);
    }


    private async Task<PromotionDto> TaoKhuyenMaiAsync(System.Net.Http.Headers.AuthenticationHeaderValue authQuanLy, string ten, string loai, decimal giaTri, int? soLuongGioiHan = null)
        => await DocDataAsync<PromotionDto>(await GuiAsync(HttpMethod.Post, "/api/v1/promotions", authQuanLy, new PromotionRequest
        {
            TenKM = ten,
            LoaiKM = loai,
            GiaTri = giaTri,
            PhanTramKM = loai == "PHAN_TRAM" ? giaTri : null,
            NgayBatDau = HomNay,
            NgayKetThuc = HomNay.AddDays(100),
            SoLuongGioiHan = soLuongGioiHan
        }), HttpStatusCode.Created);
}
