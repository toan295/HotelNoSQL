using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistDeepInvoiceTests : ReceptionistDeep2Base
{
    public ReceptionistDeepInvoiceTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string Url = "/api/v1/invoices";

    private async Task<(List<InvoiceSummaryDto> Items, JsonElement Meta)> TimAsync(string query, AuthenticationHeaderValue? auth = null)
    {
        var kq = await ThuAsync(HttpMethod.Get, $"{Url}?{query}", auth ?? AuthLeTan);
        Assert.True(kq.Status == HttpStatusCode.OK, $"GET {Url}?{query} mong 200, nhận {(int)kq.Status}: {Cat(kq.Raw)}");
        return (kq.Doc<List<InvoiceSummaryDto>>()!, kq.Json().GetProperty("meta"));
    }

    private async Task<string> KhachTenAsync(string hoTen, string soDT)
    {
        var kq = await DocDataAsync<HotelNoSQL.Api.DTOs.Guests.GuestDto>(await GuiAsync(HttpMethod.Post, "/api/v1/guests", AuthLeTan,
            new HotelNoSQL.Api.DTOs.Guests.GuestRequest { HoTen = hoTen, SoDT = soDT, CCCD = "0793" + soDT[2..] }), HttpStatusCode.Created);
        return kq.MaKhach;
    }

    private async Task<(string MaPhieuDat, string MaPhieuNhan, string MaPhong, string MaHD)> HoaDonTheoPhieuAsync(string maKhach, string maLoai, int soNguoi = 1, string? maDV = null, int soLuongDV = 0, int soDemO = 0, string? cccd = null)
    {
        var phieu = await PhieuCocAsync(maKhach, maLoai, 1, 0, 1);
        var phong = phieu.PhongDaGiu[0].MaPhong;
        var nhan = cccd is null ? await NhanTheoPhieuAsync(phieu.MaPhieuDat, soNguoi, phong)
            : await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, UrlNhan(phieu.MaPhieuDat), AuthLeTan,
                new { phongNhan = new[] { phong }, khach = new[] { new { maPhong = phong, soNguoi, cccd } } }), HttpStatusCode.Created);
        if (maDV is not null) Assert.Equal(HttpStatusCode.Created, (await GuiAsync(HttpMethod.Post, $"{UrlLuot(nhan.MaPhieuNhan, phong)}/services", AuthLeTan, new { maDV, soLuong = soLuongDV })).StatusCode);
        if (soDemO > 0) await LuiNgayNhanAsync(nhan.MaPhieuNhan, soDemO);
        var tra = await TraPhongAsync(nhan.MaPhieuNhan, phong);
        return (phieu.MaPhieuDat, nhan.MaPhieuNhan, phong, tra.MaHoaDon!);
    }



    [Fact]
    public async Task LTHD02_TimKiemVaBoLoc()
    {
        await DangNhap2Async();
        var (maLoai, p) = await TaoLoaiPhongGiaAsync("LT HD2", 500_000m, "LT811", "LT812");
        const string ten = "Nguyễn Thị Ánh Xuân LTHD2";
        var khach = await KhachTenAsync(ten, "0389600011");
        var h = await HoaDonTheoPhieuAsync(khach, maLoai);
        await DatTinhTrangAsync(h.MaPhong, TinhTrangPhong.VC);
        var khach2 = await KhachTenAsync("Trần Văn Bình LTHD2", "0389600012");
        var h2 = await HoaDonTheoPhieuAsync(khach2, maLoai);
        await ThuAsync(HttpMethod.Post, $"{Url}/{h2.MaHD}/payments", AuthLeTan, new { hinhThucThanhToan = "TIEN_MAT", soTien = 100_000 });

        async Task Co(string kb, string q)
        {
            var (items, _) = await TimAsync($"q={Uri.EscapeDataString(q)}&pageSize=100");
            Khang(kb, items.Any(x => x.MaHD == h.MaHD), $"tìm '{q}' phải ra hóa đơn {h.MaHD}, thực tế ra {items.Count} hóa đơn: {string.Join(",", items.Select(x => x.MaHD).Take(5))}");
        }
        await Co("HD-02a mã hóa đơn", h.MaHD);
        await Co("HD-02b một phần mã hóa đơn", h.MaHD[^8..]);
        await Co("HD-02c mã phiếu nhận", h.MaPhieuNhan);
        await Co("HD-02d mã phiếu đặt", h.MaPhieuDat);
        await Co("HD-02e họ tên có dấu", "Ánh Xuân");
        await Co("HD-02f họ tên không phân biệt hoa thường", "ánh xuân lthd2");
        await Co("HD-02g số điện thoại", "0389600011");
        await Co("HD-02h một phần số điện thoại", "389600011");
        await Co("HD-02i mã phòng", h.MaPhong);
        await Co("HD-02i2 gõ một phần mã phòng (không có chữ P đầu)", h.MaPhong[1..]);
        await Co("HD-02j họ tên KHÔNG DẤU (lễ tân hay gõ không dấu)", "anh xuan lthd2");
        await Co("HD-02k họ tên không dấu, chữ thường, bỏ đ/Đ", "nguyen thi anh xuan");

        foreach (var q in new[] { "%", "_", "'", "\"", "' OR 1=1 --", "<script>", "[a-z]", "\\", "KHONG-CO-LTHD2-XYZ" })
        {
            var kq = await ThuAsync(HttpMethod.Get, $"{Url}?q={Uri.EscapeDataString(q)}", AuthLeTan);
            Mong($"HD-02l tìm '{q}'", kq, HttpStatusCode.OK);
            if (kq.Status == HttpStatusCode.OK) KhangBang($"HD-02l2 '{q}'", 0, kq.Doc<List<InvoiceSummaryDto>>()!.Count, "ký tự đặc biệt không phải ký tự đại diện, không có hóa đơn khớp");
        }
        Mong("HD-02m từ khóa 200 ký tự", await ThuAsync(HttpMethod.Get, $"{Url}?q={new string('a', 200)}", AuthLeTan), HttpStatusCode.OK);
        MongLoi4xx("HD-02m2 từ khóa 201 ký tự", await ThuAsync(HttpMethod.Get, $"{Url}?q={new string('a', 201)}", AuthLeTan));

        Mong("HD-02n trạng thái sai", await ThuAsync(HttpMethod.Get, $"{Url}?trangThai=XYZ", AuthLeTan), HttpStatusCode.BadRequest, "TRANG_THAI_KHONG_HOP_LE");
        Mong("HD-02n2 trạng thái là số", await ThuAsync(HttpMethod.Get, $"{Url}?trangThai=7", AuthLeTan), HttpStatusCode.BadRequest, "TRANG_THAI_KHONG_HOP_LE");
        var (chua, _) = await TimAsync($"q=LTHD2&trangThai=CHUA_THANH_TOAN&pageSize=100");
        Khang("HD-02o", chua.Any(x => x.MaHD == h.MaHD) && chua.All(x => x.TrangThaiThanhToan == "CHUA_THANH_TOAN") && chua.All(x => x.MaHD != h2.MaHD), "lọc chưa thanh toán");
        var (mot, _) = await TimAsync($"q=LTHD2&trangThai=THANH_TOAN_MOT_PHAN&pageSize=100");
        Khang("HD-02o2", mot.Any(x => x.MaHD == h2.MaHD) && mot.All(x => x.TrangThaiThanhToan == "THANH_TOAN_MOT_PHAN"), "lọc thanh toán một phần");
        var (du, _) = await TimAsync($"q=LTHD2&trangThai=DA_THANH_TOAN&pageSize=100");
        KhangBang("HD-02o3", 0, du.Count, "chưa có hóa đơn nào của LTHD2 đã thanh toán đủ");

        Mong("HD-02p từ ngày > đến ngày", await ThuAsync(HttpMethod.Get, $"{Url}?tuNgay={HomNay:yyyy-MM-dd}&denNgay={HomNay.AddDays(-1):yyyy-MM-dd}", AuthLeTan), HttpStatusCode.BadRequest, "KHOANG_NGAY_KHONG_HOP_LE");
        MongLoi4xx("HD-02p2 ngày sai định dạng", await ThuAsync(HttpMethod.Get, $"{Url}?tuNgay=abc", AuthLeTan));
        MongLoi4xx("HD-02p3 ngày không tồn tại", await ThuAsync(HttpMethod.Get, $"{Url}?tuNgay=2026-02-31", AuthLeTan));
        var (homNay, _) = await TimAsync($"q=LTHD2&tuNgay={HomNay:yyyy-MM-dd}&denNgay={HomNay:yyyy-MM-dd}&pageSize=100");
        KhangBang("HD-02q", 2, homNay.Count, "lọc ngày lập hôm nay thấy cả hai hóa đơn");
        var (qk, _) = await TimAsync($"q=LTHD2&denNgay={HomNay.AddDays(-1):yyyy-MM-dd}&pageSize=100");
        KhangBang("HD-02q2", 0, qk.Count, "đến ngày hôm qua thì không thấy");
        var (tl, _) = await TimAsync($"q=LTHD2&tuNgay={HomNay.AddDays(1):yyyy-MM-dd}&pageSize=100");
        KhangBang("HD-02q3", 0, tl.Count, "từ ngày mai thì không thấy");

        var (qh, _) = await TimAsync("q=LTHD2&quaHan=true&pageSize=100");
        KhangBang("HD-02r", 0, qh.Count, "chưa hóa đơn nào quá hạn");
        var (kh, _) = await TimAsync("q=LTHD2&quaHan=false&pageSize=100");
        KhangBang("HD-02r2", 2, kh.Count, "lọc chưa quá hạn thấy 2");
        MongLoi4xx("HD-02r5 quaHan không phải bool", await ThuAsync(HttpMethod.Get, $"{Url}?quaHan=maybe", AuthLeTan));

        var (ra, _) = await TimAsync($"q={h2.MaHD}");
        if (ra.Count == 1)
        {
            var d = ra[0];
            KhangBang("HD-02s", "Trần Văn Bình LTHD2", d.HoTenKhach, "tên khách trên dòng");
            KhangBang("HD-02s2", h2.MaPhieuDat, d.MaPhieuDat, "mã phiếu đặt");
            KhangBang("HD-02s3", h2.MaPhong, d.DanhSachPhong, "danh sách phòng");
            KhangBang("HD-02s4", 100_000m, d.DaThanhToan, "đã thu");
            KhangBang("HD-02s5", d.TongTien - 100_000m, d.ConNo, "còn nợ");
            Khang("HD-02s6", d.LanThuCuoi is not null && d.HinhThucThuCuoi == "TIEN_MAT", "lần thu cuối + hình thức");
        }
        else Loi.Add($"[HD-02s] tìm theo mã hóa đơn phải ra đúng 1 dòng, thực tế {ra.Count}");
        KetThuc();
    }


    [Fact]
    public async Task LTHD03_PhanTrangVaSapXep_KhongBaoGioLoi500()
    {
        await DangNhap2Async();
        var (maLoai, p) = await TaoLoaiPhongGiaAsync("LT HD3", 500_000m, "LT821", "LT822", "LT823");
        for (var i = 0; i < 3; i++)
        {
            var k = await KhachTenAsync($"Khách LTHD3 số {i}", $"038960002{i}");
            var h = await HoaDonTheoPhieuAsync(k, maLoai, 1, null, 0, 0);
            await DatTinhTrangAsync(h.MaPhong, TinhTrangPhong.VC);
        }

        foreach (var q in new[] { "page=0", "page=-1", "page=-2147483648", "page=2147483647", "page=99999999", "pageSize=0", "pageSize=-5", "pageSize=1000", "pageSize=2147483647", "pageSize=-2147483648",
                                  "page=2147483647&pageSize=100", "page=3&pageSize=1", "sapXep=con_no", "sapXep=tong_tien", "sapXep=qua_han", "sapXep=moi", "sapXep=KHONG-CO", "sapXep=' OR 1=1" })
        {
            var kq = await ThuAsync(HttpMethod.Get, $"{Url}?q=LTHD3&{q}", AuthLeTan);
            if (kq.Status != HttpStatusCode.OK) Loi.Add($"[HD-03a {q}] mong 200 nhận {(int)kq.Status} {kq.Code}: {Cat(kq.Raw)}");
        }
        MongLoi4xx("HD-03b page là chữ", await ThuAsync(HttpMethod.Get, $"{Url}?page=abc", AuthLeTan));
        MongLoi4xx("HD-03b2 pageSize là chữ", await ThuAsync(HttpMethod.Get, $"{Url}?pageSize=abc", AuthLeTan));
        MongLoi4xx("HD-03b3 page tràn int", await ThuAsync(HttpMethod.Get, $"{Url}?page=99999999999", AuthLeTan));

        var (tr1, meta1) = await TimAsync("q=LTHD3&pageSize=2&page=1");
        var (tr2, _) = await TimAsync("q=LTHD3&pageSize=2&page=2");
        var (tr3, _) = await TimAsync("q=LTHD3&pageSize=2&page=3");
        KhangBang("HD-03c", 2, tr1.Count, "trang 1 có 2 dòng");
        KhangBang("HD-03c2", 1, tr2.Count, "trang 2 có 1 dòng");
        KhangBang("HD-03c3", 0, tr3.Count, "trang 3 trống");
        KhangBang("HD-03c4", 3, meta1.GetProperty("totalItems").GetInt32(), "tổng số");
        KhangBang("HD-03c5", 2, meta1.GetProperty("totalPages").GetInt32(), "số trang");
        Khang("HD-03c6", tr1.Concat(tr2).Select(x => x.MaHD).Distinct().Count() == 3, "các trang không trùng / không sót hóa đơn");
        var (lon, metaLon) = await TimAsync("q=LTHD3&pageSize=1000");
        KhangBang("HD-03d", 100, metaLon.GetProperty("pageSize").GetInt32(), "pageSize bị chặn ở 100");
        var (am, metaAm) = await TimAsync("q=LTHD3&page=-4&pageSize=-3");
        KhangBang("HD-03d2", 1, metaAm.GetProperty("page").GetInt32(), "page âm quy về 1");
        KhangBang("HD-03d3", 1, metaAm.GetProperty("pageSize").GetInt32(), "pageSize âm quy về 1");
        _ = lon; _ = am;
        var (conNo, _) = await TimAsync("q=LTHD3&sapXep=con_no&pageSize=100");
        Khang("HD-03e", conNo.Zip(conNo.Skip(1), (a, b) => a.ConNo >= b.ConNo).All(x => x), "sắp xếp theo còn nợ giảm dần");
        var (moi, _) = await TimAsync("q=LTHD3&pageSize=100");
        Khang("HD-03f", moi.Zip(moi.Skip(1), (a, b) => a.NgayLap >= b.NgayLap).All(x => x), "mặc định mới nhất trước");
        KetThuc();
    }


    [Fact]
    public async Task LTHD04_BatBienTien_MoiHoaDonVaThongKe()
    {
        await DangNhap2Async();
        var (maLoai, p) = await TaoLoaiPhongGiaAsync("LT HD4", 500_000m, "LT831", "LT832", "LT833");
        var dv = await TaoDichVuAsync("LTHD Giặt 4", 35_000m);
        var k1 = await KhachTenAsync("Khách LTHD4 A", "0389600031");
        var k2 = await KhachTenAsync("Khách LTHD4 B", "0389600032");
        var k3 = await KhachTenAsync("Khách LTHD4 C", "0389600033");
        var a = await HoaDonTheoPhieuAsync(k1, maLoai, 1, dv, 3, 2);
        await DatTinhTrangAsync(a.MaPhong, TinhTrangPhong.VC);
        var b = await HoaDonTheoPhieuAsync(k2, maLoai, 3, null, 0, 1);
        await DatTinhTrangAsync(b.MaPhong, TinhTrangPhong.VC);
        var c = await HoaDonTheoPhieuAsync(k3, maLoai);
        await ThuAsync(HttpMethod.Post, $"{Url}/{b.MaHD}/payments", AuthLeTan, new { hinhThucThanhToan = "TIEN_MAT", soTien = 100_000 });
        var conLai = (await HoaDonAsync(c.MaHD)).ConNo;
        await ThuAsync(HttpMethod.Post, $"{Url}/{c.MaHD}/payments", AuthLeTan, new { hinhThucThanhToan = "TIEN_MAT", soTien = conLai });

        var tat = new List<InvoiceSummaryDto>();
        for (var trang = 1; trang < 20; trang++)
        {
            var (items, meta) = await TimAsync($"page={trang}&pageSize=100");
            tat.AddRange(items);
            if (trang >= meta.GetProperty("totalPages").GetInt32()) break;
        }
        Khang("HD-04a", tat.Count >= 3, $"có ít nhất 3 hóa đơn, thực tế {tat.Count}");
        KhangBang("HD-04a2", tat.Count, tat.Select(x => x.MaHD).Distinct().Count(), "không trùng hóa đơn giữa các trang");
        foreach (var x in tat)
        {
            var daThu = x.DaThanhToan;
            if (x.ConNo != Math.Max(0, x.TongTien - daThu)) Loi.Add($"[HD-04b {x.MaHD}] còn nợ {x.ConNo} ≠ max(0, tổng {x.TongTien} − đã thu {daThu})");
            var tt = daThu >= x.TongTien ? "DA_THANH_TOAN" : daThu > 0 ? "THANH_TOAN_MOT_PHAN" : "CHUA_THANH_TOAN";
            if (x.TrangThaiThanhToan != tt) Loi.Add($"[HD-04c {x.MaHD}] trạng thái {x.TrangThaiThanhToan} nhưng tổng {x.TongTien} / đã thu {daThu} → phải là {tt}");
            if (x.ThuThua) Loi.Add($"[HD-04d {x.MaHD}] hóa đơn thu thừa: đã thu {daThu} > tổng {x.TongTien}");
            if (x.TongTien < 0) Loi.Add($"[HD-04e {x.MaHD}] tổng tiền âm {x.TongTien}");
        }
        var mau = tat.OrderByDescending(x => x.NgayLap).Take(30).Concat(tat.Where(x => new[] { a.MaHD, b.MaHD, c.MaHD }.Contains(x.MaHD))).DistinctBy(x => x.MaHD);
        foreach (var x in mau)
        {
            var ct = await HoaDonAsync(x.MaHD);
            if (ct.TongTien != x.TongTien || ct.DaThanhToan != x.DaThanhToan || ct.ConNo != x.ConNo || ct.TrangThaiThanhToan != x.TrangThaiThanhToan)
                Loi.Add($"[HD-04f {x.MaHD}] danh sách (tổng {x.TongTien}/thu {x.DaThanhToan}/nợ {x.ConNo}/{x.TrangThaiThanhToan}) lệch chi tiết ({ct.TongTien}/{ct.DaThanhToan}/{ct.ConNo}/{ct.TrangThaiThanhToan})");
            var tqRaw = await ThuAsync(HttpMethod.Get, $"{Url}/{x.MaHD}/overview", AuthLeTan);
            if (tqRaw.Status != HttpStatusCode.OK) { Loi.Add($"[HD-04g {x.MaHD}] tổng quan trả {(int)tqRaw.Status}: {Cat(tqRaw.Raw)}"); continue; }
            var tq = tqRaw.Doc<InvoiceOverviewDto>()!;
            if (tq.TongTien != ct.TongTien || tq.DaThu != ct.DaThanhToan || tq.ConNo != ct.ConNo || tq.TrangThaiThanhToan != ct.TrangThaiThanhToan)
                Loi.Add($"[HD-04h {x.MaHD}] tổng quan lệch chi tiết: {tq.TongTien}/{tq.DaThu}/{tq.ConNo}/{tq.TrangThaiThanhToan} so với {ct.TongTien}/{ct.DaThanhToan}/{ct.ConNo}/{ct.TrangThaiThanhToan}");
            if (!tq.CongThucKhop) Loi.Add($"[HD-04i {x.MaHD}] công thức tiền không khớp: {tq.CongThucGhiChu}");
            var cong = ct.TienPhong + ct.TienDV + ct.PhuThu - ct.TienDaCoc - tq.TongGiamGia;
            if (cong != ct.TongTien) Loi.Add($"[HD-04j {x.MaHD}] phòng {ct.TienPhong} + dịch vụ {ct.TienDV} + phụ thu {ct.PhuThu} − cọc {ct.TienDaCoc} − giảm giá {tq.TongGiamGia} = {cong} ≠ tổng {ct.TongTien}");
        }

        var st = await LayAsync<InvoiceStatsDto>($"{Url}/stats", AuthLeTan);
        KhangBang("HD-05a", tat.Count, st.TongHoaDon, "số hóa đơn");
        KhangBang("HD-05b", tat.Sum(x => x.TongTien), st.TongTien, "tổng tiền");
        KhangBang("HD-05c", tat.Sum(x => x.DaThanhToan), st.DaThu, "đã thu");
        KhangBang("HD-05d", tat.Sum(x => x.ConNo), st.ConNo, "còn nợ");
        KhangBang("HD-05e", tat.Count(x => x.TrangThaiThanhToan == "CHUA_THANH_TOAN"), st.SoChuaThanhToan, "số chưa thanh toán");
        KhangBang("HD-05f", tat.Count(x => x.TrangThaiThanhToan == "THANH_TOAN_MOT_PHAN"), st.SoThanhToanMotPhan, "số một phần");
        KhangBang("HD-05g", tat.Count(x => x.TrangThaiThanhToan == "DA_THANH_TOAN"), st.SoDaThanhToan, "số đã thanh toán");
        KhangBang("HD-05h", st.SoChuaThanhToan + st.SoThanhToanMotPhan + st.SoDaThanhToan, st.TongHoaDon, "ba nhóm trạng thái cộng lại = tổng");
        KhangBang("HD-05i", st.TongTien - st.DaThu, st.ConNo - tat.Where(x => x.DaThanhToan > x.TongTien).Sum(x => x.DaThanhToan - x.TongTien), "tổng − đã thu = công nợ − tiền thu thừa");
        KhangBang("HD-05j", tat.Count(x => x.QuaHan), st.SoQuaHan, "số quá hạn");
        var stLoc = await LayAsync<InvoiceStatsDto>($"{Url}/stats?q=LTHD4&trangThai=THANH_TOAN_MOT_PHAN", AuthLeTan);
        KhangBang("HD-05k", 1, stLoc.TongHoaDon, "thống kê có lọc: 1 hóa đơn thanh toán một phần của LTHD4");
        var tkChuaLoc = await ThuAsync(HttpMethod.Get, $"{Url}/stats?trangThai=XYZ", AuthLeTan);
        Mong("HD-05l thống kê với trạng thái sai", tkChuaLoc, HttpStatusCode.BadRequest, "TRANG_THAI_KHONG_HOP_LE");
        KetThuc();
    }


    [Fact]
    public async Task LTHD06_TongQuanVaChiTietHoaDon_KhopFolioLucTraPhong()
    {
        await DangNhap2Async();
        var (maLoai, p) = await TaoLoaiPhongGiaAsync("LT HD6", 500_000m, "LT841", "LT842");
        var dv = await TaoDichVuAsync("LTHD Giặt 6", 35_000m, "kg");
        var khach = await KhachTenAsync("Lê Hoàng Nam LTHD6", "0389600061");
        var tao = await ThuAsync(HttpMethod.Post, "/api/v1/promotions", AuthQuanLy, new { tenKM = "LT KM HD6", phanTramKM = 10, giaTri = 10, loaiKM = "PHAN_TRAM", ngayBatDau = HomNay.AddDays(-1), ngayKetThuc = HomNay.AddDays(60), soLuongGioiHan = 5 });
        Mong("HD-06a tạo khuyến mãi", tao, HttpStatusCode.Created);
        var km = tao.Status == HttpStatusCode.Created ? tao.Data().GetProperty("maKM").GetString() : null;
        var phieu0 = await TaoPhieuDatAsync(AuthLeTan, khach, maLoai, 1, HomNay, HomNay.AddDays(3), km);
        var phieu = await XacNhanCocAsync(AuthLeTan, phieu0.MaPhieuDat);
        var phong = phieu.PhongDaGiu[0].MaPhong;
        var nhan = await NhanTheoPhieuAsync(phieu.MaPhieuDat, 3, phong);
        await GuiAsync(HttpMethod.Post, $"{UrlLuot(nhan.MaPhieuNhan, phong)}/services", AuthLeTan, new { maDV = dv, soLuong = 4 });
        await LuiNgayNhanAsync(nhan.MaPhieuNhan, 2);
        var info = await InfoTraAsync(nhan.MaPhieuNhan, phong);
        var tra = await TraPhongAsync(nhan.MaPhieuNhan, phong, new { conPhaiThuDaXem = info.TongHopFolio.ConPhaiThu });
        var hd = await HoaDonAsync(tra.MaHoaDon!);

        KhangBang("HD-06b", info.TongHopFolio.TienPhong, hd.TienPhong, "tiền phòng");
        KhangBang("HD-06b2", info.TongHopFolio.PhuThu, hd.PhuThu, "phụ thu");
        KhangBang("HD-06b3", info.TongHopFolio.TienDichVu, hd.TienDV, "dịch vụ");
        KhangBang("HD-06b4", info.TongHopFolio.ConPhaiThu, hd.TongTien, "tổng phải thu");
        KhangBang("HD-06b5", 1_000_000m, hd.TienPhong, "2 đêm × 500.000");
        KhangBang("HD-06b6", 200_000m, hd.PhuThu, "1 người vượt × 100.000 × 2 đêm");
        KhangBang("HD-06b7", 140_000m, hd.TienDV, "4 × 35.000");
        var tongDong = hd.ChiTietHoaDon.Sum(x => x.ThanhTien);
        KhangBang("HD-06c", hd.TongTien + hd.TienDaCoc, tongDong, "tổng các dòng chi tiết (kể cả khuyến mãi âm) = tổng phải thu + cọc đã dùng");
        Khang("HD-06c2", hd.ChiTietHoaDon.Any(x => x.LoaiKhoanMuc == "TIEN_PHONG") && hd.ChiTietHoaDon.Any(x => x.LoaiKhoanMuc == "DICH_VU") && hd.ChiTietHoaDon.Any(x => x.LoaiKhoanMuc == "PHU_THU"), "có đủ các loại dòng");
        if (km is not null) Khang("HD-06c3", hd.ChiTietHoaDon.Any(x => x.LoaiKhoanMuc == "KHUYEN_MAI" && x.ThanhTien < 0), "có dòng khuyến mãi âm");

        var tq = await LayAsync<InvoiceOverviewDto>($"{Url}/{hd.MaHD}/overview", AuthLeTan);
        KhangBang("HD-06d", khach, tq.MaKhach, "tổng quan: mã khách");
        KhangBang("HD-06d2", "Lê Hoàng Nam LTHD6", tq.HoTenKhach, "tổng quan: tên khách");
        KhangBang("HD-06d3", "0389600061", tq.SoDTKhach, "tổng quan: SĐT");
        KhangBang("HD-06d4", nhan.MaPhieuNhan, tq.MaPhieuNhan, "tổng quan: phiếu nhận");
        KhangBang("HD-06d5", phieu.MaPhieuDat, tq.MaPhieuDat, "tổng quan: phiếu đặt");
        KhangBang("HD-06d6", "QUAY_LE_TAN", tq.NguonDat, "tổng quan: nguồn đặt");
        KhangBang("HD-06d7", 1, tq.Phong.Count, "tổng quan: một phòng");
        if (tq.Phong.Count == 1)
        {
            KhangBang("HD-06d8", phong, tq.Phong[0].MaPhong, "phòng");
            KhangBang("HD-06d9", 2, tq.Phong[0].SoDem, "số đêm trong tổng quan khớp tiền phòng");
        }
        Khang("HD-06e", tq.NguoiLap.Contains("NV02"), $"người lập hóa đơn 'Họ tên (Mã NV)', thực tế '{tq.NguoiLap}'");
        KhangBang("HD-06f", hd.TongTien, tq.TongTien, "tổng tiền");
        KhangBang("HD-06f2", true, tq.CongThucKhop, "công thức khớp");
        KhangBang("HD-06g", 0, tq.ThanhToan.Count, "chưa có khoản thu");

        var thu = await ThuAsync(HttpMethod.Post, $"{Url}/{hd.MaHD}/payments", AuthLeTan, new { hinhThucThanhToan = "TIEN_MAT", soTien = 100_000, maGiaoDich = "LTHD6-1" });
        Mong("HD-06h thu 100.000", thu, HttpStatusCode.Created);
        var tq2 = await LayAsync<InvoiceOverviewDto>($"{Url}/{hd.MaHD}/overview", AuthLeTan);
        KhangBang("HD-06i", 1, tq2.ThanhToan.Count, "một khoản thu");
        if (tq2.ThanhToan.Count == 1)
        {
            KhangBang("HD-06i2", 100_000m, tq2.ThanhToan[0].SoTien, "số tiền");
            KhangBang("HD-06i3", "TIEN_MAT_QUAY", tq2.ThanhToan[0].Nguon, "nguồn khoản thu");
            KhangBang("HD-06i4", "LTHD6-1", tq2.ThanhToan[0].MaGiaoDich, "mã giao dịch");
            Khang("HD-06i5", tq2.ThanhToan[0].NguoiThu.Contains("NV02"), $"người thu 'Họ tên (Mã NV)', thực tế '{tq2.ThanhToan[0].NguoiThu}'");
        }
        KhangBang("HD-06j", hd.TongTien - 100_000m, tq2.ConNo, "còn nợ sau khi thu");
        KhangBang("HD-06j2", "THANH_TOAN_MOT_PHAN", tq2.TrangThaiThanhToan, "trạng thái");
        Khang("HD-06k", tq2.LichSu.Count > 0, "lịch sử hóa đơn có sự kiện");
        KetThuc();
    }
}
