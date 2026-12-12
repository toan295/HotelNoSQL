using System.Net;
using System.Net.Http.Headers;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Guests;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistDeepSecurity2Tests : ReceptionistDeep2Base
{
    public ReceptionistDeepSecurity2Tests(IntegrationTestFixture fixture) : base(fixture)
    {
    }




    private static string SuaPhanGiua(string jwt)
    {
        var p = jwt.Split('.');
        if (p.Length != 3) return jwt + "x";
        var m = p[1].ToCharArray();
        m[m.Length / 2] = m[m.Length / 2] == 'A' ? 'B' : 'A';
        return $"{p[0]}.{new string(m)}.{p[2]}";
    }


    [Fact]
    public async Task LTBM04_TruongThua_BiBoQuaVaKhongDoiSoLieuThat()
    {
        await DangNhap2Async();
        var (maLoai, p) = await TaoLoaiPhongGiaAsync("LT BM4", 500_000m, "LTH01", "LTH02", "LTH03");
        var (maCao, cao) = await TaoLoaiTuyChinhAsync("LT BM4 CAO", 2, 800_000m, 100_000m, "LTH04");
        var dv = await TaoDichVuAsync("LTBM Nước 4", 10_000m);
        var k = await TaoKhachAsync(AuthLeTan, "0389900011");

        var vl = await ThuAsync(HttpMethod.Post, "/api/v1/check-ins", AuthLeTan, new { maKhach = k, ngayTraDuKien = HomNay.AddDays(2), donGia = 1, tongTien = 1, trangThai = "DA_TRA_PHONG", khach = new[] { new { maPhong = p[0], soNguoi = 1, donGia = 1 } } });
        Mong("BM-04a nhận vãng lai kèm trường thừa", vl, HttpStatusCode.Created);
        if (vl.Status != HttpStatusCode.Created) { KetThuc(); return; }
        var pn = vl.Doc<CheckInResultDto>()!.MaPhieuNhan;
        KhangBang("BM-04a2", 500_000m, vl.Doc<CheckInResultDto>()!.PhongDaNhan[0].DonGia, "đơn giá lấy từ bảng giá, không từ body");
        KhangBang("BM-04a3", "OC", await TinhTrangAsync(p[0]), "trạng thái từ body bị bỏ qua");

        var gd = await ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, p[0])}/services", AuthLeTan, new { maDV = dv, soLuong = 3, thanhTien = 1, donGia = 1, maPhong = p[1], nguoiGhi = "quanly" });
        Mong("BM-04b ghi dịch vụ kèm trường thừa", gd, HttpStatusCode.Created);
        if (gd.Status == HttpStatusCode.Created)
        {
            var d = gd.Doc<StayServiceUsageDto>()!;
            KhangBang("BM-04b2", 30_000m, d.ThanhTien, "thành tiền = 3 × 10.000");
            KhangBang("BM-04b3", p[0], d.MaPhong, "phòng lấy từ đường dẫn");
            KhangBang("BM-04b4", "letan", d.NguoiGhi, "người ghi lấy từ token");
        }

        var dp = await ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, p[0])}/change-room", AuthLeTan, new { maPhongMoi = cao[0], ghiChu = "Đổi LTBM04", donGia = 1, chenhLechGia = 0, loaiDoi = "NGANG_HANG", maYeuCauNangHang = (int?)null });
        Mong("BM-04c đổi phòng kèm trường thừa", dp, HttpStatusCode.OK);
        if (dp.Status == HttpStatusCode.OK)
        {
            KhangBang("BM-04c2", 300_000m, dp.Doc<ChangeRoomResultDto>()!.ChenhLechGia, "chênh lệch theo bảng giá");
            KhangBang("BM-04c3", "NANG_HANG", dp.Doc<ChangeRoomResultDto>()!.LoaiDoi, "loại đổi do máy chủ tính");
            KhangBang("BM-04c4", 800_000m, await DocCsdlAsync(db => db.ChiTietPhieuNhans.Where(x => x.MaPhieuNhan == pn && x.MaPhong == cao[0]).Select(x => x.DonGia).FirstAsync()), "đơn giá lượt mới");
        }

        var gh = await ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, cao[0])}/extend", AuthLeTan, new { ngayTraMoi = HomNay.AddDays(4), donGia = 1, tienThemDuKien = 0 });
        Mong("BM-04d gia hạn kèm trường thừa", gh, HttpStatusCode.OK);
        if (gh.Status == HttpStatusCode.OK) KhangBang("BM-04d2", 800_000m, gh.Doc<ExtendStayResultDto>()!.DonGia, "đơn giá gia hạn theo lượt ở");

        var info = await InfoTraAsync(pn, cao[0]);
        var tra = await ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, cao[0])}/check-out", AuthLeTan, new { conPhaiThuDaXem = info.TongHopFolio.ConPhaiThu, tongTien = 1, maNV = "NV99", tongCong = 0 });
        Mong("BM-04e trả phòng kèm trường thừa", tra, HttpStatusCode.OK);
        if (tra.Status == HttpStatusCode.OK)
        {
            var hd = await HoaDonAsync(tra.Doc<CheckOutResultDto>()!.MaHoaDon!);
            KhangBang("BM-04e2", info.TongHopFolio.ConPhaiThu, hd.TongTien, "tổng hóa đơn theo folio, không theo body");
            KhangBang("BM-04e3", "NV02", hd.MaNV, "nhân viên lập lấy từ token");

            var thu = await ThuAsync(HttpMethod.Post, $"/api/v1/invoices/{hd.MaHD}/payments", AuthLeTan, new { hinhThucThanhToan = "TIEN_MAT", soTien = 1000, trangThaiThanhToan = "DA_THANH_TOAN", tongTien = 1000, maNV = "NV99", thoiGianThanhToan = "2020-01-01T00:00:00", maTaiKhoanThuNgan = "NV99", daThanhToan = 99999999 });
            Mong("BM-04f thu tiền kèm trường thừa", thu, HttpStatusCode.Created);
            if (thu.Status == HttpStatusCode.Created)
            {
                var h = thu.Doc<InvoiceDto>()!;
                KhangBang("BM-04f2", "THANH_TOAN_MOT_PHAN", h.TrangThaiThanhToan, "trạng thái do máy chủ tính");
                KhangBang("BM-04f3", hd.TongTien - 1000m, h.ConNo, "còn nợ đúng");
                KhangBang("BM-04f4", "NV02", h.ChiTietThanhToan.Single().MaTaiKhoanThuNgan, "người thu lấy từ token");
                Khang("BM-04f5", h.ChiTietThanhToan.Single().ThoiGianThanhToan.Year >= 2026, "thời gian thu do máy chủ ghi");
            }
        }

        var tk = await ThuAsync(HttpMethod.Post, "/api/v1/guests", AuthLeTan, raw: "{\"maKhach\":\"KH1\",\"hoTen\":\"Khách LTBM04 mass\",\"soDT\":\"0389900012\",\"soLuotO\":99,\"tongChiTieu\":99999999,\"conNo\":0,\"loaiKhach\":\"DOANH_NGHIEP\"}");
        Mong("BM-04g tạo khách kèm trường thừa", tk, HttpStatusCode.Created);
        if (tk.Status == HttpStatusCode.Created)
        {
            var g = tk.Doc<GuestDto>()!;
            KhangBang("BM-04g2", false, g.MaKhach == "KH1", "mã khách không do body quyết định");
            KhangBang("BM-04g3", 0, g.SoLuotO, "số lượt ở không do body quyết định");
            KhangBang("BM-04g4", "CA_NHAN", g.LoaiKhach, "loại khách do máy chủ tính");
        }
        KetThuc();
    }


    [Fact]
    public async Task LTBM05_NhatKy_DuNguoiThaoTacVaKhongLoCccd()
    {
        await DangNhap2Async();
        var (maLoai, p) = await TaoLoaiPhongGiaAsync("LT BM5", 500_000m, "LTI01", "LTI02");
        const string cccdKhach = "079500000501";
        const string cccdNhan = "079500000502";
        var kh = await TaoKhachKhongCccdAsync("0389900021", "Khách LTBM05");
        var phieu = await PhieuCocAsync(kh, maLoai, 1, 0, 1);
        var phong = phieu.PhongDaGiu[0].MaPhong;
        var nhan = await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, UrlNhan(phieu.MaPhieuDat), AuthLeTan,
            new { phongNhan = new[] { phong }, khach = new[] { new { maPhong = phong, soNguoi = 1, cccd = cccdNhan } } }), HttpStatusCode.Created);
        await ThuAsync(HttpMethod.Put, $"/api/v1/guests/{kh}", AuthLeTan, new { hoTen = "Khách LTBM05 sửa", soDT = "0389900021", cccd = cccdKhach });
        var tra = await TraPhongAsync(nhan.MaPhieuNhan, phong);
        var vuot = await ThuAsync(HttpMethod.Post, $"/api/v1/invoices/{tra.MaHoaDon}/payments", AuthLeTan, new { hinhThucThanhToan = "TIEN_MAT", soTien = 999_999_999 });
        var tuChoi = await ThuAsync(HttpMethod.Post, $"/api/v1/invoices/{tra.MaHoaDon}/payments", AuthQuanLy, new { hinhThucThanhToan = "TIEN_MAT", soTien = 1000 });
        Mong("BM-05a thu vượt nợ", vuot, HttpStatusCode.BadRequest, "SO_TIEN_VUOT_QUA_CON_NO");
        Mong("BM-05b quản lý thu tiền", tuChoi, HttpStatusCode.Forbidden);

        var nkKhach = await NhatKyAsync($"q={kh}");
        var nkPn = await NhatKyAsync($"q={nhan.MaPhieuNhan}");
        var nkHd = await NhatKyAsync($"q={tra.MaHoaDon}");
        var tatCa = nkKhach.Concat(nkPn).Concat(nkHd).Concat(await NhatKyAsync($"q={phieu.MaPhieuDat}")).DistinctBy(x => x.MaNhatKy).ToList();
        foreach (var hanhDong in new[] { "TAO_KHACH", "CAP_NHAT_KHACH", "NHAN_PHONG", "CAP_NHAT_CCCD_KHI_NHAN_PHONG", "TRA_PHONG" })
            Khang($"BM-05c {hanhDong}", tatCa.Any(x => x.HanhDong == hanhDong && x.TaiKhoan == "letan" && x.KetQua == "THANH_CONG"), $"thiếu nhật ký {hanhDong} của letan");
        foreach (var x in tatCa.Where(x => x.KetQua == "THANH_CONG" && x.HanhDong is "TAO_KHACH" or "CAP_NHAT_KHACH" or "NHAN_PHONG" or "CAP_NHAT_CCCD_KHI_NHAN_PHONG" or "TRA_PHONG"))
            Khang($"BM-05d {x.HanhDong}", !string.IsNullOrEmpty(x.MaNguoiThucHien) && !string.IsNullOrEmpty(x.HoTenNguoiThucHien) && x.VaiTro == "LE_TAN" && x.ThoiGian > DateTime.Now.AddMinutes(-30), $"nhật ký thiếu mã / họ tên / vai trò người thực hiện hoặc thời gian: {x.MaNguoiThucHien}/{x.HoTenNguoiThucHien}/{x.VaiTro}/{x.ThoiGian:HH:mm:ss}");
        foreach (var x in tatCa)
            Khang("BM-05e", !(x.ChiTiet ?? "").Contains(cccdKhach) && !(x.ChiTiet ?? "").Contains(cccdNhan), $"nhật ký {x.HanhDong} chứa CCCD đầy đủ: {Cat(x.ChiTiet ?? "", 150)}");
        var thatBai = nkHd.FirstOrDefault(x => x.KetQua == "THAT_BAI");
        Khang("BM-05f", thatBai is not null && thatBai.TaiKhoan == "letan" && thatBai.MaLoi == "SO_TIEN_VUOT_QUA_CON_NO", $"thao tác thất bại phải được ghi kèm mã lỗi, thực tế {thatBai?.KetQua}/{thatBai?.MaLoi}");
        var tc = nkHd.FirstOrDefault(x => x.KetQua == "TU_CHOI");
        Khang("BM-05g", tc is not null && tc.TaiKhoan == "quanly", $"thao tác bị từ chối phải được ghi kèm người thử, thực tế {tc?.KetQua}/{tc?.TaiKhoan}");
        KetThuc();
    }


    [Fact]
    public async Task LTBM06_DongThoi_KhongBaoGioDatTrungPhong()
    {
        await DangNhap2Async();
        var k = await TaoKhachAsync(AuthLeTan, "0389900031");

        var (loai1, _) = await TaoLoaiPhongGiaAsync("LT BM6A", 500_000m, "LTJ01");
        var kq = await ChayDongThoiAsync(8, i => GuiAsync(HttpMethod.Post, "/api/v1/bookings", i % 2 == 0 ? AuthLeTan : AuthLeTan2,
            new { loaiDatPhong = "CA_NHAN", maKhach = k, ngayDonDuKien = HomNay.AddDays(10), ngayTraDuKien = HomNay.AddDays(11), phongCanDat = new[] { new { maLoai = loai1, soLuong = 1 } } }));
        Khang("BM-06a2", kq.All(x => (int)x.Status < 500), "không lỗi 500\n" + MoTa(kq));
        var maPhieus = kq.Where(x => x.Status == HttpStatusCode.Created).Select(x => System.Text.Json.JsonDocument.Parse(x.Body).RootElement.GetProperty("data").GetProperty("maPhieuDat").GetString()!).ToList();
        var coc = await ChayDongThoiAsync(maPhieus.Count, i => GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{maPhieus[i]}/confirm-deposit", i % 2 == 0 ? AuthLeTan : AuthLeTan2));
        KhangBang("BM-06a", 1, coc.Count(x => x.Status == HttpStatusCode.OK), "loại 1 phòng, 8 lần cọc cùng lúc: đúng 1 phiếu giữ được phòng\n" + MoTa(coc));
        Khang("BM-06a3", coc.All(x => (int)x.Status < 500), "không lỗi 500\n" + MoTa(coc));

        for (var vong = 1; vong <= 6; vong++)
        {
            var (loai, ph) = await TaoLoaiPhongGiaAsync($"LT BM6B{vong}", 500_000m, $"LTK0{vong}");
            var (_, pn) = await VangLaiNhanAsync(ph[0], $"038990004{vong}", 1, 1);
            var kqs = await ChayDongThoiAsync(2, i => i == 0
                ? GuiAsync(HttpMethod.Post, $"{UrlLuot(pn, ph[0])}/extend", AuthLeTan, new { ngayTraMoi = HomNay.AddDays(4) })
                : GuiAsync(HttpMethod.Post, "/api/v1/bookings", AuthLeTan2, new { loaiDatPhong = "CA_NHAN", maKhach = k, ngayDonDuKien = HomNay.AddDays(2), ngayTraDuKien = HomNay.AddDays(3), phongCanDat = new[] { new { maLoai = loai, soLuong = 1 } } }));
            var giaHanOk = kqs[0].Status == HttpStatusCode.OK;
            var datOk = false;
            if (kqs[1].Status == HttpStatusCode.Created)
            {
                var ma = System.Text.Json.JsonDocument.Parse(kqs[1].Body).RootElement.GetProperty("data").GetProperty("maPhieuDat").GetString()!;
                datOk = (await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{ma}/confirm-deposit", AuthLeTan2)).StatusCode == HttpStatusCode.OK;
            }
            Khang($"BM-06b vòng {vong}", !(giaHanOk && datOk), $"CẢ gia hạn (tới +4) lẫn phiếu đặt (+2→+3) cùng thành công trên một phòng: ĐẶT TRÙNG PHÒNG\n{MoTa(kqs)}");
            Khang($"BM-06b2 vòng {vong}", kqs.All(x => (int)x.Status < 500), "không lỗi 500\n" + MoTa(kqs));
        }

        for (var vong = 1; vong <= 6; vong++)
        {
            var (loai, ph) = await TaoLoaiPhongGiaAsync($"LT BM6C{vong}", 500_000m, $"LTL0{vong}");
            var kv = await TaoKhachAsync(AuthLeTan, $"038990005{vong}");
            var kqs = await ChayDongThoiAsync(2, i => i == 0
                ? GuiAsync(HttpMethod.Post, "/api/v1/check-ins", AuthLeTan, new { maKhach = kv, ngayTraDuKien = HomNay.AddDays(2), khach = new[] { new { maPhong = ph[0], soNguoi = 1 } } })
                : GuiAsync(HttpMethod.Post, "/api/v1/bookings", AuthLeTan2, new { loaiDatPhong = "CA_NHAN", maKhach = k, ngayDonDuKien = HomNay.AddDays(1), ngayTraDuKien = HomNay.AddDays(2), phongCanDat = new[] { new { maLoai = loai, soLuong = 1 } } }));
            var datC = false;
            if (kqs[1].Status == HttpStatusCode.Created)
            {
                var ma = System.Text.Json.JsonDocument.Parse(kqs[1].Body).RootElement.GetProperty("data").GetProperty("maPhieuDat").GetString()!;
                datC = (await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{ma}/confirm-deposit", AuthLeTan2)).StatusCode == HttpStatusCode.OK;
            }
            Khang($"BM-06c vòng {vong}", !(kqs[0].Status == HttpStatusCode.Created && datC), $"CẢ khách vãng lai (tới +2) lẫn phiếu đặt (+1→+2) cùng thành công trên một phòng: ĐẶT TRÙNG PHÒNG\n{MoTa(kqs)}");
        }
        KetThuc();
    }


    [Fact]
    public async Task LTBM07_DuLieuQuaLon_BaoLoi4xxKhongSapMayChu()
    {
        await DangNhap2Async();
        var (_, p) = await TaoLoaiPhongGiaAsync("LT BM7", 500_000m, "LTM01");
        var (_, _, hd, _) = await TaoHoaDonConNoAsync(p[0], "0389900061");
        var lon = new string('x', 1_000_000);
        MongLoi4xx("BM-07a họ tên 1MB", await ThuAsync(HttpMethod.Post, "/api/v1/guests", AuthLeTan, new { hoTen = lon, soDT = "0389900062" }));
        MongLoi4xx("BM-07b mã giao dịch 1MB", await ThuAsync(HttpMethod.Post, $"/api/v1/invoices/{hd}/payments", AuthLeTan, new { hinhThucThanhToan = "TIEN_MAT", soTien = 1000, maGiaoDich = lon }));
        MongLoi4xx("BM-07c lý do đổi phòng 1MB", await ThuAsync(HttpMethod.Post, "/api/v1/stays/CI1/PLTM01/change-room", AuthLeTan, new { maPhongMoi = "PLTM01", ghiChu = lon }));
        MongLoi4xx("BM-07d từ khóa tìm hóa đơn 1MB", await ThuAsync(HttpMethod.Get, $"/api/v1/invoices?q={lon[..5000]}", AuthLeTan));
        MongLoi4xx("BM-07e JSON lồng sâu", await ThuAsync(HttpMethod.Post, "/api/v1/guests", AuthLeTan, raw: new string('[', 5000) + new string(']', 5000)));
        MongLoi4xx("BM-07f mảng phòng nhận 100.000 phần tử", await ThuAsync(HttpMethod.Post, "/api/v1/bookings/BK1/check-in", AuthLeTan, raw: "{\"phongNhan\":[" + string.Join(",", Enumerable.Repeat("\"P1\"", 100_000)) + "]}"));
        Mong("BM-07g sau các lần quá lớn, API vẫn sống", await ThuAsync(HttpMethod.Get, "/api/v1/invoices?pageSize=1", AuthLeTan), HttpStatusCode.OK);
        KetThuc();
    }
}
