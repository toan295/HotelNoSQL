using System.Net;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Services;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistStayTests : ManagerTestBase
{
    public ReceptionistStayTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private Task<HttpResponseMessage> NhanAsync(string maPhieu, BookingCheckInRequest body) => GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{maPhieu}/check-in", AuthLeTan, body);

    private Task<HttpResponseMessage> TraAsync(string maPhieuNhan, string maPhong, bool treGio = false)
        => GuiAsync(HttpMethod.Post, $"/api/v1/stays/{maPhieuNhan}/{maPhong}/check-out", AuthLeTan, new CheckOutRequest { ApDungPhuThuTreGio = treGio });

    private Task<HttpResponseMessage> GiaHanAsync(System.Net.Http.Headers.AuthenticationHeaderValue auth, string maPhieuNhan, string maPhong, DateOnly ngay, string? lyDo = "Khách xin ở thêm")
        => GuiAsync(HttpMethod.Post, $"/api/v1/stays/{maPhieuNhan}/{maPhong}/extend", auth, new ExtendStayRequest { NgayTraMoi = ngay, LyDo = lyDo });

    private async Task<BookingDto> LayPhieuAsync(string maPhieu) => await LayAsync<BookingDto>($"/api/v1/bookings/{maPhieu}", AuthLeTan);


    [Fact]
    public async Task CheckIn_PhieuDaNhan_VaCheckOut_PhieuChuyenDaTraPhong_PhongVeVD_LapHoaDon()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT Trả phòng", 500_000m, "9181", "9182");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0393002001");
        var phieu = await TaoPhieuDatDaXacNhanAsync(AuthLeTan, maKhach, maLoai, 2);

        var nhan = await DocDataAsync<CheckInResultDto>(await NhanAsync(phieu.MaPhieuDat, YeuCauNhanPhong(2, phongs.ToArray())), HttpStatusCode.Created);
        Assert.Equal("DA_NHAN_PHONG", nhan.TrangThaiPhieuDat);
        Assert.All(nhan.PhongDaNhan, x => Assert.Equal("OC", x.TinhTrangPhong));
        Assert.All(phongs, p => Assert.Equal("OC", LayPhongAsync(p).Result.TinhTrang));
        var luot = await LayAsync<List<StaySummaryDto>>("/api/v1/stays", AuthLeTan);
        Assert.All(phongs, p => Assert.Equal(phieu.NgayTraDuKien, luot.Single(x => x.MaPhong == p).NgayTraDuKien));

        var dv = await DocDataAsync<ServiceDto>(await GuiAsync(HttpMethod.Post, "/api/v1/services", AuthQuanLy, new ServiceRequest { TenDV = "LT Minibar", GiaDV = 30_000m, DonViTinh = "chai" }), HttpStatusCode.Created);
        await DocDataAsync<StayServiceUsageDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/stays/{nhan.MaPhieuNhan}/{phongs[0]}/services", AuthLeTan, new AddStayServiceRequest { MaDV = dv.MaDV, SoLuong = 3 }), HttpStatusCode.Created);
        var folio = await LayAsync<FolioDto>($"/api/v1/stays/{nhan.MaPhieuNhan}/{phongs[0]}/folio", AuthLeTan);
        Assert.Equal(90_000m, folio.TongHopFolio.TienDichVu);

        var tra1 = await DocDataAsync<CheckOutResultDto>(await TraAsync(nhan.MaPhieuNhan, phongs[0]), HttpStatusCode.OK);
        Assert.Null(tra1.MaHoaDon);
        Assert.Equal("VD", tra1.TinhTrangPhong);
        Assert.Equal("DA_NHAN_PHONG", (await LayPhieuAsync(phieu.MaPhieuDat)).TrangThai);

        var tra2 = await DocDataAsync<CheckOutResultDto>(await TraAsync(nhan.MaPhieuNhan, phongs[1]), HttpStatusCode.OK);
        Assert.NotNull(tra2.MaHoaDon);
        Assert.Equal("DA_TRA_PHONG", (await LayPhieuAsync(phieu.MaPhieuDat)).TrangThai);
        Assert.All(phongs, p => Assert.Equal("VD", LayPhongAsync(p).Result.TinhTrang));
        Assert.Contains(await TimPhieuAsync("trangThai=DA_TRA_PHONG&q=" + phieu.MaPhieuDat), x => x.MaPhieuDat == phieu.MaPhieuDat);

        var hd = await LayAsync<InvoiceDto>($"/api/v1/invoices/{tra2.MaHoaDon}", AuthLeTan);
        Assert.Equal(1_000_000m, hd.TienPhong);
        Assert.Equal(90_000m, hd.TienDV);
        Assert.Equal(500_000m, hd.TienDaCoc);
        Assert.Equal(590_000m, hd.TongTien);
        var thu = await DocDataAsync<InvoiceDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/invoices/{tra2.MaHoaDon}/payments", AuthLeTan,
            new PaymentRequest { HinhThucThanhToan = "TIEN_MAT", SoTien = 590_000m }), HttpStatusCode.Created);
        Assert.Equal("DA_THANH_TOAN", thu.TrangThaiThanhToan);

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/cancel", AuthLeTan, new CancelBookingRequest()), HttpStatusCode.Conflict, "KHONG_THE_HUY_DA_NHAN_PHONG");
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/no-show", AuthLeTan, new NoShowRequest()), HttpStatusCode.Conflict, "KHONG_THE_DANH_DAU_KHONG_DEN");
        await DocLoiAsync(await GuiAsync(HttpMethod.Put, $"/api/v1/bookings/{phieu.MaPhieuDat}", AuthLeTan, new UpdateBookingRequest { NgayTraDuKien = HomNay.AddDays(5), LyDo = "x" }), HttpStatusCode.Conflict, "KHONG_THE_SUA_DA_NHAN_PHONG");

        var lai = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 2, HomNay, HomNay.AddDays(1));
        Assert.Equal(phongs.OrderBy(x => x), lai.PhongDaGiu.Select(x => x.MaPhong).OrderBy(x => x));
    }


    [Fact]
    public async Task NhanPhongSom_CanCoLyDoVaPhongTrong_DoiNgayDonVaTinhLaiGia_GhiNhatKy()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT Nhận sớm", 500_000m, "9191");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0393002004");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(1), HomNay.AddDays(3));
        await XacNhanCocAsync(AuthLeTan, phieu.MaPhieuDat);
        Assert.Equal(1_000_000m, phieu.TongTienDuKien);

        var loi = await DocLoiAsync(await NhanAsync(phieu.MaPhieuDat, YeuCauNhanPhong(2, phongs[0])), HttpStatusCode.Conflict, "CHUA_DEN_NGAY_NHAN");
        Assert.Contains("nhận sớm", loi.Error.Message);
        var yeuCau = YeuCauNhanPhong(2, phongs[0]);
        yeuCau.NhanSom = true;
        await DocLoiAsync(await NhanAsync(phieu.MaPhieuDat, yeuCau), HttpStatusCode.BadRequest, "THIEU_LY_DO");

        yeuCau.LyDo = "Khách đáp chuyến bay sớm";
        var nhan = await DocDataAsync<CheckInResultDto>(await NhanAsync(phieu.MaPhieuDat, yeuCau), HttpStatusCode.Created);
        Assert.Equal("DA_NHAN_PHONG", nhan.TrangThaiPhieuDat);
        Assert.Equal("OC", (await LayPhongAsync(phongs[0])).TinhTrang);

        var sau = await LayPhieuAsync(phieu.MaPhieuDat);
        Assert.Equal(HomNay, sau.NgayDonDuKien);
        Assert.Equal(1_500_000m, sau.TongTienDuKien);

        var dong = Assert.Single(await NhatKyAsync($"q={phieu.MaPhieuDat}"), x => x.HanhDong == "NHAN_PHONG_SOM");
        Assert.Equal("letan", dong.TaiKhoan);
        Assert.Contains($"ngayDonCu={HomNay.AddDays(1):yyyy-MM-dd}; ngayNhan={HomNay:yyyy-MM-dd}", dong.ChiTiet);
        Assert.Contains("tongCu=1000000; tongMoi=1500000", dong.ChiTiet);
        Assert.Contains("lyDo=Khách đáp chuyến bay sớm", dong.ChiTiet);

        var folio = await LayAsync<FolioDto>($"/api/v1/stays/{nhan.MaPhieuNhan}/{phongs[0]}/folio", AuthLeTan);
        Assert.Equal(500_000m, folio.TongHopFolio.TienPhong);
    }

    [Fact]
    public async Task NhanPhongSom_PhongDangCoDatPhongKhacTruocDo_BiTuChoi()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT Nhận sớm vướng", 500_000m, "9192");
        var maKhachA = await TaoKhachAsync(AuthLeTan, "0393002005");
        var maKhachB = await TaoKhachAsync(AuthLeTan, "0393002006");
        var a = await TaoPhieuDatAsync(AuthLeTan, maKhachA, maLoai, 1, HomNay, HomNay.AddDays(1));
        await XacNhanCocAsync(AuthLeTan, a.MaPhieuDat);
        var b = await TaoPhieuDatAsync(AuthLeTan, maKhachB, maLoai, 1, HomNay.AddDays(1), HomNay.AddDays(3));
        await XacNhanCocAsync(AuthLeTan, b.MaPhieuDat);

        var yeuCau = YeuCauNhanPhong(2, phongs[0]);
        yeuCau.NhanSom = true;
        yeuCau.LyDo = "Muốn vào sớm";
        var loi = await DocLoiAsync(await NhanAsync(b.MaPhieuDat, yeuCau), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        Assert.Contains(phongs[0], loi.Error.Message);
        Assert.Equal(HomNay.AddDays(1), (await LayPhieuAsync(b.MaPhieuDat)).NgayDonDuKien);
        Assert.Equal("DA_XAC_NHAN", (await LayPhieuAsync(b.MaPhieuDat)).TrangThai);
        Assert.NotNull(a);
    }


    [Fact]
    public async Task GiaHan_PhieuDat_KiemTraNgayVaVaChamDatPhongKhac_GhiNhatKy()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT Gia hạn", 500_000m, "9193");
        var maKhachA = await TaoKhachAsync(AuthLeTan, "0393002007");
        var maKhachB = await TaoKhachAsync(AuthLeTan, "0393002008");
        var a = await TaoPhieuDatDaXacNhanAsync(AuthLeTan, maKhachA, maLoai, 1);
        var b = await TaoPhieuDatAsync(AuthLeTan, maKhachB, maLoai, 1, HomNay.AddDays(3), HomNay.AddDays(5));
        var nhan = await DocDataAsync<CheckInResultDto>(await NhanAsync(a.MaPhieuDat, YeuCauNhanPhong(2, phongs[0])), HttpStatusCode.Created);

        await DocLoiAsync(await GiaHanAsync(AuthLeTan, nhan.MaPhieuNhan, phongs[0], HomNay), HttpStatusCode.BadRequest, "NGAY_TRA_KHONG_HOP_LE");
        await DocLoiAsync(await GiaHanAsync(AuthLeTan, nhan.MaPhieuNhan, phongs[0], HomNay.AddDays(1)), HttpStatusCode.BadRequest, "NGAY_TRA_KHONG_HOP_LE");

        var loi = await DocLoiAsync(await GiaHanAsync(AuthLeTan, nhan.MaPhieuNhan, phongs[0], HomNay.AddDays(4)), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        Assert.Contains(b.MaPhieuDat, loi.Error.Message);
        var kq = await DocDataAsync<ExtendStayResultDto>(await GiaHanAsync(AuthLeTan, nhan.MaPhieuNhan, phongs[0], HomNay.AddDays(3)), HttpStatusCode.OK);
        Assert.Equal(HomNay.AddDays(1), kq.NgayTraDuKienCu);
        Assert.Equal(HomNay.AddDays(3), kq.NgayTraDuKienMoi);
        Assert.Equal(2, kq.SoDemThem);
        Assert.Equal(1_000_000m, kq.TienThemDuKien);

        Assert.Equal(HomNay.AddDays(3), (await LayPhieuAsync(a.MaPhieuDat)).NgayTraDuKien);
        Assert.Equal(HomNay.AddDays(3), (await LayAsync<List<StaySummaryDto>>("/api/v1/stays", AuthLeTan)).Single(x => x.MaPhong == phongs[0]).NgayTraDuKien);

        var dong = Assert.Single(await NhatKyAsync($"q={nhan.MaPhieuNhan}"), x => x.HanhDong == "GIA_HAN");
        Assert.Equal("letan", dong.TaiKhoan);
        Assert.Contains($"ngayTraCu={HomNay.AddDays(1):yyyy-MM-dd}; ngayTraMoi={HomNay.AddDays(3):yyyy-MM-dd}; soDemThem=2", dong.ChiTiet);

        Assert.Equal(HttpStatusCode.Forbidden, (await GiaHanAsync(AuthQuanLy, nhan.MaPhieuNhan, phongs[0], HomNay.AddDays(3))).StatusCode);
        await DocDataAsync<CheckOutResultDto>(await TraAsync(nhan.MaPhieuNhan, phongs[0]), HttpStatusCode.OK);
        await DocLoiAsync(await GiaHanAsync(AuthLeTan, nhan.MaPhieuNhan, phongs[0], HomNay.AddDays(3)), HttpStatusCode.Conflict, "LUOT_LUU_TRU_DA_KET_THUC");
        await DocLoiAsync(await GiaHanAsync(AuthLeTan, "CI00000000-9999", phongs[0], HomNay.AddDays(3)), HttpStatusCode.NotFound, "KHONG_TIM_THAY_LUOT_LUU_TRU");
    }

    [Fact]
    public async Task KhachVangLai_KhaiNgayTraDuKien_GiaHanDuoc_VaKhongKhaiThiGiaHanTuHomNay()
    {
        await DangNhapCacVaiTroAsync();
        var (_, phongs) = await TaoLoaiPhongGiaAsync("LT Vãng lai", 500_000m, "9194", "9195");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0393002009");

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, "/api/v1/check-ins", AuthLeTan, new WalkInCheckInRequest
        {
            MaKhach = maKhach, NgayTraDuKien = HomNay, Khach = new() { new() { MaPhong = phongs[0], SoNguoi = 1 } }
        }), HttpStatusCode.BadRequest, "NGAY_TRA_KHONG_HOP_LE");

        var nhan = await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, "/api/v1/check-ins", AuthLeTan, new WalkInCheckInRequest
        {
            MaKhach = maKhach, NgayTraDuKien = HomNay.AddDays(2), Khach = new() { new() { MaPhong = phongs[0], SoNguoi = 1 } }
        }), HttpStatusCode.Created);
        Assert.Null(nhan.MaPhieuDat);
        Assert.Equal(HomNay.AddDays(2), (await LayAsync<List<StaySummaryDto>>("/api/v1/stays", AuthLeTan)).Single(x => x.MaPhong == phongs[0]).NgayTraDuKien);
        var kq = await DocDataAsync<ExtendStayResultDto>(await GiaHanAsync(AuthLeTan, nhan.MaPhieuNhan, phongs[0], HomNay.AddDays(4)), HttpStatusCode.OK);
        Assert.Equal(2, kq.SoDemThem);

        var maKhach2 = await TaoKhachAsync(AuthLeTan, "0393002010");
        await DocLoiAsync(await GuiAsync(HttpMethod.Post, "/api/v1/check-ins", AuthLeTan, new WalkInCheckInRequest
        {
            MaKhach = maKhach2, Khach = new() { new() { MaPhong = phongs[1], SoNguoi = 1 } }
        }), HttpStatusCode.BadRequest, "THIEU_NGAY_TRA");
        var nhan2 = await NhanPhongWalkInAsync(AuthLeTan, maKhach2, phongs[1], 1);
        Assert.Equal(HomNay.AddDays(1), (await LayAsync<List<StaySummaryDto>>("/api/v1/stays", AuthLeTan)).Single(x => x.MaPhong == phongs[1]).NgayTraDuKien);
        var kq2 = await DocDataAsync<ExtendStayResultDto>(await GiaHanAsync(AuthLeTan, nhan2.MaPhieuNhan, phongs[1], HomNay.AddDays(3)), HttpStatusCode.OK);
        Assert.Equal(HomNay.AddDays(1), kq2.NgayTraDuKienCu);
        Assert.Equal(2, kq2.SoDemThem);
    }


    [Fact]
    public async Task DoiPhong_PhanLoaiNangHaNgangHang_HaHangCanLyDo_GhiNhatKy()
    {
        await DangNhapCacVaiTroAsync();
        var (_, re) = await TaoLoaiPhongGiaAsync("LT Đổi rẻ", 300_000m, "9111", "9113");
        var (_, dat) = await TaoLoaiPhongGiaAsync("LT Đổi đắt", 800_000m, "9112", "9114");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0393002011");
        var nhan = await NhanPhongWalkInAsync(AuthLeTan, maKhach, dat[0], 1);
        string Url(string p) => $"/api/v1/stays/{nhan.MaPhieuNhan}/{p}/change-room";

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, Url(dat[0]), AuthLeTan, new ChangeRoomRequest { MaPhongMoi = re[0] }), HttpStatusCode.BadRequest, "THIEU_LY_DO");
        var ha = await DocDataAsync<ChangeRoomResultDto>(await GuiAsync(HttpMethod.Post, Url(dat[0]), AuthLeTan, new ChangeRoomRequest { MaPhongMoi = re[0], GhiChu = "Điều hòa phòng đắt hỏng, khách đồng ý xuống phòng rẻ" }), HttpStatusCode.OK);
        Assert.Equal("HA_HANG", ha.LoaiDoi);
        Assert.Equal(-500_000m, ha.ChenhLechGia);
        Assert.Equal("VD", (await LayPhongAsync(dat[0])).TinhTrang);
        Assert.Equal("OC", (await LayPhongAsync(re[0])).TinhTrang);

        var ngang = await DocDataAsync<ChangeRoomResultDto>(await GuiAsync(HttpMethod.Post, Url(re[0]), AuthLeTan, new ChangeRoomRequest { MaPhongMoi = re[1], GhiChu = "Đổi phòng theo yêu cầu khách" }), HttpStatusCode.OK);
        Assert.Equal("NGANG_HANG", ngang.LoaiDoi);
        Assert.Equal(0m, ngang.ChenhLechGia);

        var nang = await DocDataAsync<ChangeRoomResultDto>(await GuiAsync(HttpMethod.Post, Url(re[1]), AuthLeTan, new ChangeRoomRequest { MaPhongMoi = dat[1], GhiChu = "Đổi phòng theo yêu cầu khách" }), HttpStatusCode.OK);
        Assert.Equal("NANG_HANG", nang.LoaiDoi);
        Assert.Equal(500_000m, nang.ChenhLechGia);

        var nk = await NhatKyAsync($"q={nhan.MaPhieuNhan}");
        var dHa = Assert.Single(nk, x => x.HanhDong == "DOI_PHONG" && x.ChiTiet!.Contains("loai=HA_HANG"));
        Assert.Contains("lyDo=Điều hòa phòng đắt hỏng", dHa.ChiTiet);
        Assert.Equal("letan", dHa.TaiKhoan);
        Assert.Single(nk, x => x.HanhDong == "DOI_PHONG" && x.ChiTiet!.Contains("loai=NANG_HANG"));
        Assert.Single(nk, x => x.HanhDong == "DOI_PHONG" && x.ChiTiet!.Contains("loai=NGANG_HANG"));

        await DocLoiAsync(await GuiAsync(HttpMethod.Post, Url(dat[1]), AuthLeTan, new ChangeRoomRequest { MaPhongMoi = dat[0], GhiChu = "Quay lại" }), HttpStatusCode.Conflict, "PHONG_CHUA_SAN_SANG");
    }


    [Fact]
    public async Task DichVu_LeTanThemVaHuyDongGhiNham_ChiKhiChuaLapHoaDon_BatBuocLyDo()
    {
        await DangNhapCacVaiTroAsync();
        var (_, phongs) = await TaoLoaiPhongGiaAsync("LT Dịch vụ", 500_000m, "9251");
        var dv = await DocDataAsync<ServiceDto>(await GuiAsync(HttpMethod.Post, "/api/v1/services", AuthQuanLy, new ServiceRequest { TenDV = "LT Giặt ủi", GiaDV = 50_000m, DonViTinh = "kg" }), HttpStatusCode.Created);
        var maKhach = await TaoKhachAsync(AuthLeTan, "0393002012");
        var nhan = await NhanPhongWalkInAsync(AuthLeTan, maKhach, phongs[0], 1);
        var urlDv = $"/api/v1/stays/{nhan.MaPhieuNhan}/{phongs[0]}/services";

        var dong1 = await DocDataAsync<StayServiceUsageDto>(await GuiAsync(HttpMethod.Post, urlDv, AuthLeTan, new AddStayServiceRequest { MaDV = dv.MaDV, SoLuong = 5 }), HttpStatusCode.Created);
        Assert.Equal(250_000m, dong1.ThanhTien);
        var dong2 = await DocDataAsync<StayServiceUsageDto>(await GuiAsync(HttpMethod.Post, urlDv, AuthLeTan, new AddStayServiceRequest { MaDV = dv.MaDV, SoLuong = 1 }), HttpStatusCode.Created);
        Assert.Equal(300_000m, (await LayAsync<FolioDto>($"/api/v1/stays/{nhan.MaPhieuNhan}/{phongs[0]}/folio", AuthLeTan)).TongHopFolio.TienDichVu);

        await DocLoiAsync(await GuiAsync(HttpMethod.Delete, $"{urlDv}/{dong1.MaChiTietDV}", AuthLeTan), HttpStatusCode.BadRequest, "THIEU_LY_DO");
        await DocLoiAsync(await GuiAsync(HttpMethod.Delete, $"{urlDv}/999999999?lyDo=x", AuthLeTan), HttpStatusCode.NotFound, "KHONG_TIM_THAY_DONG_DICH_VU");
        var huy = await DocDataAsync<StayServiceUsageDto>(await GuiAsync(HttpMethod.Delete, $"{urlDv}/{dong1.MaChiTietDV}?lyDo=Nhap%20nham%20so%20luong", AuthLeTan), HttpStatusCode.OK);
        Assert.Equal(dong1.MaChiTietDV, huy.MaChiTietDV);
        Assert.Equal(50_000m, (await LayAsync<FolioDto>($"/api/v1/stays/{nhan.MaPhieuNhan}/{phongs[0]}/folio", AuthLeTan)).TongHopFolio.TienDichVu);
        var dong = Assert.Single(await NhatKyAsync($"q={nhan.MaPhieuNhan}"), x => x.HanhDong == "HUY_DICH_VU");
        Assert.Equal("letan", dong.TaiKhoan);
        Assert.Contains("soLuong=5; thanhTien=250000", dong.ChiTiet);
        Assert.Contains("lyDo=Nhap nham so luong", dong.ChiTiet);

        await DocDataAsync<CheckOutResultDto>(await TraAsync(nhan.MaPhieuNhan, phongs[0]), HttpStatusCode.OK);
        await DocLoiAsync(await GuiAsync(HttpMethod.Delete, $"{urlDv}/{dong2.MaChiTietDV}?lyDo=x", AuthLeTan), HttpStatusCode.Conflict, "DA_LAP_HOA_DON");
        Assert.Equal(1, await DocCsdlAsync(db => db.ChiTietSuDungDVs.CountAsync(x => x.MaPhieuNhan == nhan.MaPhieuNhan)));
    }

    [Fact]
    public async Task TraPhong_PhuThuTreGio_TinhThemMotDem_GhiNhatKy()
    {
        await DangNhapCacVaiTroAsync();
        var (_, phongs) = await TaoLoaiPhongGiaAsync("LT Trễ giờ", 500_000m, "9252");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0393002013");
        var nhan = await NhanPhongWalkInAsync(AuthLeTan, maKhach, phongs[0], 1);
        var tra = await DocDataAsync<CheckOutResultDto>(await TraAsync(nhan.MaPhieuNhan, phongs[0], treGio: true), HttpStatusCode.OK);
        Assert.Equal(500_000m, tra.TongHopFolio.PhuThu);
        Assert.Equal(1_000_000m, tra.TongHopFolio.TongCong);
        var dong = Assert.Single(await NhatKyAsync($"q={nhan.MaPhieuNhan}"), x => x.HanhDong == "TRA_PHONG");
        Assert.Contains("phuThuTreGio=True", dong.ChiTiet);
        Assert.Equal(TrangThaiChiTietPhieuNhan.DA_TRA_PHONG, await DocCsdlAsync(db => db.ChiTietPhieuNhans.Where(x => x.MaPhieuNhan == nhan.MaPhieuNhan).Select(x => x.TrangThai).SingleAsync()));
    }
}
