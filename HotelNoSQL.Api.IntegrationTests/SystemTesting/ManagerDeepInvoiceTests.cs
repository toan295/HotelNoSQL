using System.Net;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Stays;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerDeepInvoiceTests : ManagerDeepBase
{
    public ManagerDeepInvoiceTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string Url = "/api/v1/invoices";

    private async Task<InvoiceDto> HoaDonNoAsync(string tenLoai, string phong, string soDT)
    {
        var (_, phongs) = await TaoLoaiPhongGiaAsync(tenLoai, 500_000m, phong);
        return (await TaoHoaDonConNoAsync(phongs[0], soDT)).HoaDon;
    }

    private async Task<List<InvoiceSummaryDto>> TatCaAsync(string query)
    {
        var ketQua = new List<InvoiceSummaryDto>();
        for (var trang = 1; trang < 50; trang++)
        {
            var kq = await ThuAsync(HttpMethod.Get, $"{Url}?{query}&page={trang}&pageSize=100", AuthQuanLy);
            Assert.Equal(HttpStatusCode.OK, kq.Status);
            var dong = kq.Doc<List<InvoiceSummaryDto>>()!;
            ketQua.AddRange(dong);
            if (dong.Count < 100) break;
        }
        return ketQua;
    }



    [Fact]
    public async Task HD02_ThongKe_KhopDanhSach_VaCacKhoanBatBien()
    {
        await DangNhapCacVaiTroAsync();
        var (_, phongs) = await TaoLoaiPhongGiaAsync("DEEP HD2", 500_000m, "D9752", "D9753", "D9754");
        var h1 = (await TaoHoaDonConNoAsync(phongs[0], "0397200003")).HoaDon;
        var h2 = (await TaoHoaDonConNoAsync(phongs[1], "0397200004")).HoaDon;
        var h3 = (await TaoHoaDonConNoAsync(phongs[2], "0397200005")).HoaDon;
        await ThuTienMatAsync(h2.MaHD, 200_000m);
        await ThuTienMatAsync(h3.MaHD, h3.ConNo);

        foreach (var loc in new[] { "", "trangThai=CHUA_THANH_TOAN", "trangThai=THANH_TOAN_MOT_PHAN", "trangThai=DA_THANH_TOAN", $"tuNgay={HomNay:yyyy-MM-dd}&denNgay={HomNay:yyyy-MM-dd}", "quaHan=false", "choDuyet=false", "coDieuChinh=false" })
        {
            var ds = await TatCaAsync(loc);
            var st = await ThuAsync(HttpMethod.Get, $"{Url}/stats?{loc}", AuthQuanLy);
            Mong($"HD-02 stats [{loc}]", st, HttpStatusCode.OK);
            if (st.Status != HttpStatusCode.OK) continue;
            var s = st.Doc<InvoiceStatsDto>()!;
            KhangBang($"HD-02 [{loc}] tổng số", ds.Count, s.TongHoaDon);
            KhangBang($"HD-02 [{loc}] tổng tiền", ds.Sum(x => x.TongTien), s.TongTien);
            KhangBang($"HD-02 [{loc}] đã thu", ds.Sum(x => x.DaThanhToan), s.DaThu);
            KhangBang($"HD-02 [{loc}] còn nợ", ds.Sum(x => x.ConNo), s.ConNo);
            KhangBang($"HD-02 [{loc}] số chưa TT", ds.Count(x => x.TrangThaiThanhToan == "CHUA_THANH_TOAN"), s.SoChuaThanhToan);
            KhangBang($"HD-02 [{loc}] số một phần", ds.Count(x => x.TrangThaiThanhToan == "THANH_TOAN_MOT_PHAN"), s.SoThanhToanMotPhan);
            KhangBang($"HD-02 [{loc}] số đã TT", ds.Count(x => x.TrangThaiThanhToan == "DA_THANH_TOAN"), s.SoDaThanhToan);
            KhangBang($"HD-02 [{loc}] số quá hạn", ds.Count(x => x.QuaHan), s.SoQuaHan);
            KhangBang($"HD-02 [{loc}] số thu thừa", ds.Count(x => x.ThuThua), s.SoThuThua);
            Khang($"HD-02 [{loc}] chia ba trạng thái", s.SoChuaThanhToan + s.SoThanhToanMotPhan + s.SoDaThanhToan == s.TongHoaDon, "ba trạng thái phải cộng đúng tổng số");

            foreach (var x in ds)
            {
                if (x.ConNo != Math.Max(0, x.TongTien - x.DaThanhToan)) Loi.Add($"[HD-02 {x.MaHD}] ConNo {x.ConNo} != max(0, {x.TongTien} - {x.DaThanhToan})");
                var mong = x.DaThanhToan >= x.TongTien ? "DA_THANH_TOAN" : x.DaThanhToan > 0 ? "THANH_TOAN_MOT_PHAN" : "CHUA_THANH_TOAN";
                if (x.TrangThaiThanhToan != mong) Loi.Add($"[HD-02 {x.MaHD}] trạng thái {x.TrangThaiThanhToan} không khớp tiền đã thu {x.DaThanhToan}/{x.TongTien} (mong {mong})");
            }
        }
        _ = h1;
        KetThuc();
    }

    [Fact]
    public async Task HD02b_QuaHan_HoaDonTraPhongLauChuaThu_DuocDanhDauVaLocDuoc()
    {
        await DangNhapCacVaiTroAsync();
        var hd = await HoaDonNoAsync("DEEP HD2b", "D9755", "0397200006");
        var ok = await HoaDonNoAsync("DEEP HD2c", "D9756", "0397200007");
        await SuaCsdlAsync(db => db.ChiTietPhieuNhans.Where(x => x.MaPhieuNhan == hd.MaPhieuNhan)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.NgayTra, HomNay.AddDays(-60))));

        var ds = await TatCaAsync("");
        var dong = ds.Single(x => x.MaHD == hd.MaHD);
        Khang("HD-02b", dong.QuaHan && dong.SoNgayQuaHan >= 59, $"hóa đơn trả phòng 60 ngày trước còn nợ phải QUÁ HẠN ≥59 ngày (QuaHan={dong.QuaHan}, {dong.SoNgayQuaHan} ngày)");
        Khang("HD-02c", !ds.Single(x => x.MaHD == ok.MaHD).QuaHan, "hóa đơn mới trả phòng không quá hạn");
        var qh = await TatCaAsync("quaHan=true");
        Khang("HD-02d", qh.Any(x => x.MaHD == hd.MaHD) && qh.All(x => x.QuaHan) && qh.All(x => x.MaHD != ok.MaHD), "lọc quaHan=true");
        var khongQh = await TatCaAsync("quaHan=false");
        Khang("HD-02e", khongQh.All(x => !x.QuaHan) && khongQh.Any(x => x.MaHD == ok.MaHD), "lọc quaHan=false");
        var ov = await LayAsync<InvoiceOverviewDto>($"{Url}/{hd.MaHD}/overview", AuthQuanLy);
        Khang("HD-02f", ov.QuaHan && ov.CanhBao.Any(c => c.Contains("QUÁ HẠN")), "tổng quan phải cảnh báo QUÁ HẠN");
        await ThuTienMatAsync(hd.MaHD, hd.ConNo);
        Khang("HD-02g", !(await TatCaAsync("")).Single(x => x.MaHD == hd.MaHD).QuaHan, "thu đủ thì hết quá hạn");
        KetThuc();
    }




    [Fact]
    public async Task HD05_ThuTien_NhapSai_BaoDungLoi_NhapDungTinhLaiTrangThai()
    {
        await DangNhapCacVaiTroAsync();
        var hd = await HoaDonNoAsync("DEEP HD5", "D9760", "0397200011");
        var u = $"{Url}/{hd.MaHD}/payments";
        object Tra(string ht, decimal tien, string? ma = null) => new { hinhThucThanhToan = ht, soTien = tien, maGiaoDich = ma };

        Mong("HD-05a số tiền 0", await ThuAsync(HttpMethod.Post, u, AuthKeToan, Tra("TIEN_MAT", 0)), HttpStatusCode.BadRequest, "SO_TIEN_KHONG_HOP_LE");
        Mong("HD-05b số tiền âm", await ThuAsync(HttpMethod.Post, u, AuthKeToan, Tra("TIEN_MAT", -100)), HttpStatusCode.BadRequest, "SO_TIEN_KHONG_HOP_LE");
        Mong("HD-05c vượt còn nợ 1đ", await ThuAsync(HttpMethod.Post, u, AuthKeToan, Tra("TIEN_MAT", hd.ConNo + 1)), HttpStatusCode.BadRequest, "SO_TIEN_VUOT_QUA_CON_NO");
        Mong("HD-05d hình thức chuyển khoản", await ThuAsync(HttpMethod.Post, u, AuthKeToan, Tra("CHUYEN_KHOAN", 1000)), HttpStatusCode.BadRequest, "CHUYEN_KHOAN_PHAI_QUA_QR");
        Mong("HD-05e hình thức lạ", await ThuAsync(HttpMethod.Post, u, AuthKeToan, Tra("THE_TIN_DUNG", 1000)), HttpStatusCode.BadRequest, "HINH_THUC_THANH_TOAN_KHONG_HOP_LE");
        Mong("HD-05f hình thức '1' (số của CHUYEN_KHOAN)", await ThuAsync(HttpMethod.Post, u, AuthKeToan, Tra("1", 1000)), HttpStatusCode.BadRequest);
        Mong("HD-05g hình thức '0' (số của TIEN_MAT)", await ThuAsync(HttpMethod.Post, u, AuthKeToan, Tra("0", 1000)), HttpStatusCode.BadRequest, "HINH_THUC_THANH_TOAN_KHONG_HOP_LE");
        Mong("HD-05h thiếu hình thức", await ThuAsync(HttpMethod.Post, u, AuthKeToan, new { soTien = 1000 }), HttpStatusCode.BadRequest);
        MongLoi4xx("HD-05i số tiền là chữ", await ThuAsync(HttpMethod.Post, u, AuthKeToan, raw: """{"hinhThucThanhToan":"TIEN_MAT","soTien":"abc"}"""));
        MongLoi4xx("HD-05j số tiền lẻ 1000.5đ", await ThuAsync(HttpMethod.Post, u, AuthKeToan, raw: """{"hinhThucThanhToan":"TIEN_MAT","soTien":1000.5}"""));
        MongLoi4xx("HD-05k số tiền lẻ 0.01đ", await ThuAsync(HttpMethod.Post, u, AuthKeToan, raw: """{"hinhThucThanhToan":"TIEN_MAT","soTien":0.01}"""));
        MongLoi4xx("HD-05l số tiền quá lớn", await ThuAsync(HttpMethod.Post, u, AuthKeToan, raw: """{"hinhThucThanhToan":"TIEN_MAT","soTien":79228162514264337593543950335}"""));
        MongLoi4xx("HD-05m mã giao dịch 101 ký tự", await ThuAsync(HttpMethod.Post, u, AuthKeToan, Tra("TIEN_MAT", 1000, new string('x', 101))));
        Mong("HD-05n hóa đơn không tồn tại", await ThuAsync(HttpMethod.Post, $"{Url}/HD00000000-9999/payments", AuthKeToan, Tra("TIEN_MAT", 1000)), HttpStatusCode.NotFound, "KHONG_TIM_THAY_HOA_DON");
        Mong("HD-05o lễ tân thu tiền", await ThuAsync(HttpMethod.Post, u, AuthLeTan, Tra("TIEN_MAT", 1000)), HttpStatusCode.Created);
        var d1 = await HoaDonAsync(hd.MaHD);
        Khang("HD-05p", d1.ChiTietThanhToan.All(x => x.SoTien == Math.Round(x.SoTien, 0)), $"[LỖI DỮ LIỆU] có khoản thu lẻ đồng: {string.Join(", ", d1.ChiTietThanhToan.Select(x => x.SoTien))}");
        Khang("HD-05q", d1.ConNo == Math.Round(d1.ConNo, 0), $"[LỖI DỮ LIỆU] còn nợ có phần lẻ đồng: {d1.ConNo}");

        var hd2 = await HoaDonNoAsync("DEEP HD5b", "D9761", "0397200012");
        var u2 = $"{Url}/{hd2.MaHD}/payments";
        var p1 = Mong("HD-05r thu một phần", await ThuAsync(HttpMethod.Post, u2, AuthKeToan, Tra("TIEN_MAT", 200_000)), HttpStatusCode.Created).Doc<InvoiceDto>()!;
        KhangBang("HD-05s trạng thái", "THANH_TOAN_MOT_PHAN", p1.TrangThaiThanhToan);
        KhangBang("HD-05t còn nợ", hd2.ConNo - 200_000m, p1.ConNo);
        var p2 = Mong("HD-05u thu nốt đúng bằng còn nợ", await ThuAsync(HttpMethod.Post, u2, AuthKeToan, Tra("TIEN_MAT", p1.ConNo)), HttpStatusCode.Created).Doc<InvoiceDto>()!;
        KhangBang("HD-05v trạng thái", "DA_THANH_TOAN", p2.TrangThaiThanhToan);
        KhangBang("HD-05w còn nợ", 0m, p2.ConNo);
        Mong("HD-05x thu thêm khi đã đủ", await ThuAsync(HttpMethod.Post, u2, AuthKeToan, Tra("TIEN_MAT", 1000)), HttpStatusCode.Conflict, "HOA_DON_DA_THANH_TOAN_DU");
        KhangBang("HD-05y người thu", "NV02", p2.ChiTietThanhToan.First().MaTaiKhoanThuNgan ?? "", "mã nhân viên thu (lễ tân)");
        KetThuc();
    }

    [Fact]
    public async Task HD05b_MaGiaoDich_ChongGhiTrung_VaThuDongThoi()
    {
        await DangNhapCacVaiTroAsync();
        var hd = await HoaDonNoAsync("DEEP HD6", "D9762", "0397200013");
        var u = $"{Url}/{hd.MaHD}/payments";
        object Tra(decimal tien, string? ma) => new { hinhThucThanhToan = "TIEN_MAT", soTien = tien, maGiaoDich = ma };

        Mong("HD-05z1 thu có mã GD", await ThuAsync(HttpMethod.Post, u, AuthKeToan, Tra(50_000, "BIENLAI-001")), HttpStatusCode.Created);
        Mong("HD-05z2 gửi lại cùng mã & số tiền (bấm đúp)", await ThuAsync(HttpMethod.Post, u, AuthKeToan, Tra(50_000, "BIENLAI-001")), HttpStatusCode.Created);
        Mong("HD-05z3 cùng mã khác số tiền", await ThuAsync(HttpMethod.Post, u, AuthKeToan, Tra(60_000, "BIENLAI-001")), HttpStatusCode.Conflict, "MA_GIAO_DICH_DA_DUNG");
        var sau = await HoaDonAsync(hd.MaHD);
        KhangBang("HD-05z4 chỉ ghi một lần", 1, sau.ChiTietThanhToan.Count, "số dòng thanh toán");
        KhangBang("HD-05z5", 50_000m, sau.DaThanhToan, "đã thu");

        var kq = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Post, u, AuthKeToan, Tra(100_000, null)));
        var thanhCong = kq.Count(x => x.Status == HttpStatusCode.Created);
        KhangBang("HD-06a số lần thu thành công", 4, thanhCong, $"còn nợ 450.000đ chia 100.000đ\n{MoTa(kq)}");
        Khang("HD-06b", kq.All(x => x.Status is HttpStatusCode.Created or HttpStatusCode.BadRequest or HttpStatusCode.Conflict), $"phần còn lại phải 400/409, không 500:\n{MoTa(kq)}");
        var cuoi = await HoaDonAsync(hd.MaHD);
        Khang("HD-06c", cuoi.DaThanhToan <= cuoi.TongTien, $"tổng thu {cuoi.DaThanhToan} không được vượt tổng tiền {cuoi.TongTien}");
        KhangBang("HD-06d", 450_000m, cuoi.DaThanhToan, "tổng đã thu");
        KhangBang("HD-06e", 50_000m, cuoi.ConNo, "còn nợ");
        KhangBang("HD-06f", "THANH_TOAN_MOT_PHAN", cuoi.TrangThaiThanhToan);
        KetThuc();
    }


    [Fact]
    public async Task HD07_08_KhongCoGiamGiaDacBietVaDaoThanhToan()
    {
        await DangNhapCacVaiTroAsync();
        var hd = await HoaDonNoAsync("DEEP HD7", "D9763", "0397200014");
        await ThuTienMatAsync(hd.MaHD, 300_000m);

        var ov = await LayAsync<InvoiceOverviewDto>($"{Url}/{hd.MaHD}/overview", AuthKeToan);
        Khang("HD-07a", ov.ThaoTac.All(x => x.Ma is not ("XIN_GIAM_GIA" or "XIN_DAO" or "DUYET")), "bảng thao tác không còn giảm giá / đảo thanh toán / duyệt");
        Khang("HD-07b", ov.ThaoTac.Single(x => x.Ma == "SUA_XOA").ChoPhep == false, "không ai sửa tiền / xóa hóa đơn");
        Khang("HD-07c", ov.ThanhToan.All(x => x.Nguon is "TIEN_MAT_QUAY" or "CHUYEN_KHOAN_QR"), "mọi lần thu là tiền mặt quầy hoặc chuyển khoản QR");
        Khang("HD-07d", ov.CongThucKhop, $"công thức khớp: {ov.CongThucGhiChu}");

        Mong("HD-08a danh sách yêu cầu", await ThuAsync(HttpMethod.Get, "/api/v1/approvals", AuthQuanLy), HttpStatusCode.NotFound);
        Mong("HD-08b gửi giảm giá", await ThuAsync(HttpMethod.Post, "/api/v1/approvals", AuthKeToan, new { loai = "GIAM_GIA", maThamChieu = hd.MaHD, soTien = 1000, lyDo = "x" }), HttpStatusCode.NotFound);
        Mong("HD-08c tài chính cũ", await ThuAsync(HttpMethod.Get, "/api/v1/finance/summary", AuthKeToan), HttpStatusCode.NotFound);

        Mong("HD-08d thu nốt", await ThuAsync(HttpMethod.Post, $"{Url}/{hd.MaHD}/payments", AuthKeToan, new { hinhThucThanhToan = "TIEN_MAT", soTien = hd.ConNo - 300_000m }), HttpStatusCode.Created);
        KhangBang("HD-08e", "DA_THANH_TOAN", (await HoaDonAsync(hd.MaHD)).TrangThaiThanhToan);
        KetThuc();
    }
}
