using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Invoices;
using HotelNoSQL.Api.DTOs.Reports;
using HotelNoSQL.Api.DTOs.Roles;
using HotelNoSQL.Api.DTOs.Services;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerDeepReportTests : ManagerDeep3Base
{
    private const string Rp = "/api/v1/reports";
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    public ManagerDeepReportTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private static string DongVnd(decimal v) => Math.Round(v, 0, MidpointRounding.AwayFromZero).ToString("N0", Vi) + "đ";

    private string Khoang(int lui = 0, int toi = 0) => KhoangHomNay(lui, toi);

    private async Task<T> DocAsync<T>(string url, AuthenticationHeaderValue? auth = null)
    {
        var kq = await GetAsync(url, auth ?? AuthQuanLy);
        Assert.True(kq.Status == HttpStatusCode.OK, $"GET {url}: {(int)kq.Status} {Cat(kq.Raw)}");
        return kq.Doc<T>()!;
    }

    private async Task<string> MaDichVuAsync()
        => (await GetAsync("/api/v1/services", AuthQuanLy)).Doc<List<ServiceDto>>()!.First(x => x.GiaDV > 0).MaDV;

    private async Task<InvoiceDto> HoaDonConNoAsync(string soDt, params (string, int)[] dv)
    {
        var (_, p) = await TaoLoaiPhongRiengAsync(AuthQuanLy, TenDuyNhat("D3 BC"), TenPhong());
        var (_, _, hd) = await TaoHoaDonAsync(p[0], soDt, 1, dv);
        return hd;
    }



    [Fact]
    public async Task BC02_KhoangNgay_ThamSoSaiPhaiLa400KhongPhaiLoi500HoacDuLieuGia()
    {
        await DangNhapCacVaiTroAsync();
        var dungKhoang = new[] { "revenue", "occupancy", "guests", "overview", "revenue-breakdown", "bookings", "export?dinhDang=xlsx" };
        string Noi(string ep, string q) => $"{Rp}/{ep}{(ep.Contains('?') ? "&" : "?")}{q}";
        var homNay = HomNay;
        var ca = new (string Ma, string Query, int? Mong, string? Code)[]
        {
            ("thiếu from và to", "", 400, null), ("thiếu to", $"from={D(homNay)}", 400, null), ("thiếu from", $"to={D(homNay)}", 400, null),
            ("from > to", $"from={D(homNay)}&to={D(homNay.AddDays(-1))}", 400, "KHOANG_NGAY_KHONG_HOP_LE"),
            ("367 ngày", $"from={D(homNay.AddDays(-366))}&to={D(homNay)}", 400, "KHOANG_NGAY_QUA_DAI"),
            ("đúng 366 ngày", $"from={D(homNay.AddDays(-365))}&to={D(homNay)}", 200, null),
            ("năm 9999", "from=9999-12-31&to=9999-12-31", null, null), ("năm 0001", "from=0001-01-01&to=0001-01-31", null, null),
            ("ngày sai định dạng", "from=abc&to=def", 400, null), ("ngày không tồn tại", "from=2026-02-30&to=2026-03-01", 400, null),
        };
        foreach (var ep in dungKhoang)
            foreach (var (ma, q, mong, code) in ca)
            {
                var kq = await GetAsync(Noi(ep, q), AuthQuanLy);
                var ten = $"BC-02 {ep.Split('?')[0]} · {ma}";
                Khong5xx(ten, kq);
                if (mong == 400 && kq.Status != HttpStatusCode.BadRequest) Loi.Add($"[{ten}] mong 400 nhận {(int)kq.Status}");
                else if (mong == 200 && kq.Status != HttpStatusCode.OK) Loi.Add($"[{ten}] mong 200 nhận {(int)kq.Status}: {Cat(kq.Raw, 160)}");
                else if (code is not null && kq.Code != code && mong == 400 && kq.Status == HttpStatusCode.BadRequest) Loi.Add($"[{ten}] mong mã lỗi {code} nhận {kq.Code}");
            }
        Mong("BC-02 overview nhomTheo lạ", await GetAsync($"{Rp}/overview?{Khoang(2)}&nhomTheo=TUAN", AuthQuanLy), HttpStatusCode.BadRequest, "NHOM_THEO_KHONG_HOP_LE");
        Mong("BC-02 overview nhomTheo chữ thường", await GetAsync($"{Rp}/overview?{Khoang(2)}&nhomTheo=thang", AuthQuanLy), HttpStatusCode.OK);
        Mong("BC-02 xuất định dạng lạ", await GetAsync($"{Rp}/export?dinhDang=docx&{Khoang(1)}", AuthQuanLy), HttpStatusCode.BadRequest, "DINH_DANG_KHONG_HOP_LE");
        MongLoi4xx("BC-02 xuất thiếu định dạng", await GetAsync($"{Rp}/export?{Khoang(1)}", AuthQuanLy));
        KetThuc();
    }


    [Fact]
    public async Task BC03_TongQuan_KyTruocChuoiVaChiaChoKhong()
    {
        await DangNhapCacVaiTroAsync();
        var mot = await DocAsync<OverviewReportDto>($"{Rp}/overview?{Khoang()}");
        KhangBang("BC-03 một ngày: SoNgay", 1, mot.KyNay.SoNgay);
        KhangBang("BC-03 một ngày: kỳ trước là hôm qua", HomNay.AddDays(-1), mot.KyTruoc.TuNgay);
        KhangBang("BC-03 một ngày: kỳ trước kết thúc hôm qua", HomNay.AddDays(-1), mot.KyTruoc.DenNgay);
        KhangBang("BC-03 một ngày: nhóm theo NGAY", "NGAY", mot.NhomTheo);
        KhangBang("BC-03 một ngày: chuỗi 1 điểm", 1, mot.ChuoiKyNay.Count);
        var muoi = await DocAsync<OverviewReportDto>($"{Rp}/overview?{Khoang(9)}");
        KhangBang("BC-03 10 ngày: SoNgay", 10, muoi.KyNay.SoNgay);
        KhangBang("BC-03 10 ngày: kỳ trước dài 10 ngày", 10, muoi.KyTruoc.SoNgay);
        KhangBang("BC-03 10 ngày: kỳ trước liền kề", muoi.KyNay.TuNgay.AddDays(-1), muoi.KyTruoc.DenNgay);
        KhangBang("BC-03 10 ngày: chuỗi 10 điểm", 10, muoi.ChuoiKyNay.Count); KhangBang("BC-03 10 ngày: chuỗi kỳ trước 10 điểm", 10, muoi.ChuoiKyTruoc.Count);
        KhangBang("BC-03 10 ngày: tổng chuỗi doanh thu = KPI", muoi.KyNay.DoanhThu, muoi.ChuoiKyNay.Sum(x => x.DoanhThu));
        KhangBang("BC-03 10 ngày: tổng chuỗi doanh thu phòng = KPI", muoi.KyNay.DoanhThuPhong, muoi.ChuoiKyNay.Sum(x => x.DoanhThuPhong));
        KhangBang("BC-03 10 ngày: tổng chuỗi đặt phòng mới = KPI", muoi.KyNay.SoDatPhongMoi, muoi.ChuoiKyNay.Sum(x => x.SoDatPhongMoi));
        KhangBang("BC-03 10 ngày: tổng đêm khả dụng = tổng số phòng đã có của từng ngày", await KhaDungAsync(muoi.KyNay.TuNgay, muoi.KyNay.DenNgay), muoi.KyNay.SoDemPhongKhaDung);
        Khang("BC-03 công suất 0..100%", muoi.KyNay.CongSuatPhanTram is >= 0 and <= 100, muoi.KyNay.CongSuatPhanTram.ToString());
        var xaXua = await DocAsync<OverviewReportDto>($"{Rp}/overview?from=2001-01-10&to=2001-01-20");
        KhangBang("BC-03 kỳ xa xưa: doanh thu 0", 0m, xaXua.KyNay.DoanhThu);
        KhangBang("BC-03 kỳ xa xưa: thay đổi doanh thu = null", (decimal?)null, xaXua.ThayDoi.DoanhThu);
        KhangBang("BC-03 kỳ xa xưa: ADR 0, RevPAR 0 (không chia cho 0)", 0m, xaXua.KyNay.Adr + xaXua.KyNay.RevPar);
        var thang = await DocAsync<OverviewReportDto>($"{Rp}/overview?from=2025-11-15&to=2026-02-10&nhomTheo=THANG");
        KhangBang("BC-03 theo tháng 15/11/2025–10/02/2026: số điểm", 4, thang.ChuoiKyNay.Count);
        Khang("BC-03 nhãn tháng theo thứ tự", thang.ChuoiKyNay.Select(x => x.Nhan).SequenceEqual(new[] { "11/2025", "12/2025", "01/2026", "02/2026" }), string.Join(",", thang.ChuoiKyNay.Select(x => x.Nhan)));
        KhangBang("BC-03 theo tháng: SoNgay", 88, thang.KyNay.SoNgay);
        var th2 = await DocAsync<OverviewReportDto>($"{Rp}/overview?from=2028-02-01&to=2028-03-31&nhomTheo=THANG");
        KhangBang("BC-03 2028 nhuận: 2 điểm tháng (02/2028, 03/2028)", 2, th2.ChuoiKyNay.Count);
        KhangBang("BC-03 2028 nhuận: số ngày kỳ (29 + 31)", 60, th2.KyNay.SoNgay);
        KhangBang("BC-03 ≤ 93 ngày tự chọn NGAY", "NGAY", (await DocAsync<OverviewReportDto>($"{Rp}/overview?{Khoang(92)}")).NhomTheo);
        KhangBang("BC-03 94 ngày tự chọn THANG", "THANG", (await DocAsync<OverviewReportDto>($"{Rp}/overview?{Khoang(93)}")).NhomTheo);
        KetThuc();
    }




    private static int Thu(string m) => m switch { "NGHIEM_TRONG" => 0, "CANH_BAO" => 1, _ => 2 };



    [Fact]
    public async Task BC08_XuatBaoCao_ExcelPdfNoiDungKhopSoLieu()
    {
        await DangNhapCacVaiTroAsync();
        var hd = await HoaDonConNoAsync("0396800050");
        await ThuTienMatAsync(hd.MaHD, hd.ConNo);
        var r = Khoang(2);
        var ov = await DocAsync<OverviewReportDto>($"{Rp}/overview?{r}");

        var xl = await TaiAsync($"{Rp}/export?dinhDang=xlsx&{r}", AuthQuanLy);
        Mong("BC-08 xuất Excel", new KetQua(xl.Status, null, ""), HttpStatusCode.OK);
        KhangBang("BC-08 Content-Type", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", xl.Resp.Content.Headers.ContentType?.MediaType);
        var ten = xl.Resp.Content.Headers.ContentDisposition?.FileNameStar ?? xl.Resp.Content.Headers.ContentDisposition?.FileName ?? "";
        Khang("BC-08 tên file BaoCaoQuanTri_… .xlsx, không có ký tự đường dẫn", ten.Contains("BaoCaoQuanTri") && ten.TrimEnd('"').EndsWith(".xlsx") && !ten.Contains('/') && !ten.Contains('\\'), ten);
        var sheets = DocXlsx(xl.Noi);
        Khang("BC-08 Excel có ít nhất 4 trang tính (tổng quan, doanh thu, đặt phòng, công nợ)", sheets.Count >= 4, string.Join(",", sheets.Keys));
        var tatCaO = sheets.Values.SelectMany(s => s).SelectMany(row => row).ToList();
        Khang("BC-08 Excel không có ô công thức", tatCaO.All(c => !c.CoCongThuc), "");
        Khang("BC-08 doanh thu hóa đơn trong Excel khớp tổng quan API", tatCaO.Any(c => c.Gia == DongVnd(ov.KyNay.DoanhThu)), $"không tìm thấy '{DongVnd(ov.KyNay.DoanhThu)}'");
        Khang("BC-08 doanh thu phòng trong Excel khớp tổng quan API", tatCaO.Any(c => c.Gia == DongVnd(ov.KyNay.DoanhThuPhong)), $"không tìm thấy '{DongVnd(ov.KyNay.DoanhThuPhong)}'");
        Khang("BC-08 Quản lý: Excel không còn dòng chi phí vận hành / lợi nhuận tạm tính", tatCaO.All(c => !c.Gia.Contains("Chi phí vận hành") && !c.Gia.Contains("Lợi nhuận tạm tính") && !c.Gia.Contains("987.654")), "");


        var pdf = await TaiAsync($"{Rp}/export?dinhDang=pdf&{r}", AuthQuanLy);
        Mong("BC-08 xuất PDF", new KetQua(pdf.Status, null, ""), HttpStatusCode.OK);
        Khang("BC-08 PDF bắt đầu bằng %PDF và đủ lớn", pdf.Noi.Length > 2000 && System.Text.Encoding.ASCII.GetString(pdf.Noi, 0, 4) == "%PDF", $"{pdf.Noi.Length} byte");
        KhangBang("BC-08 PDF Content-Type", "application/pdf", pdf.Resp.Content.Headers.ContentType?.MediaType);
        Mong("BC-08 định dạng viết hoa XLSX được chấp nhận", new KetQua((await TaiAsync($"{Rp}/export?dinhDang=XLSX&{r}", AuthQuanLy)).Status, null, ""), HttpStatusCode.OK);
        Mong("BC-08 xuất một ngày", new KetQua((await TaiAsync($"{Rp}/export?dinhDang=xlsx&{Khoang()}", AuthQuanLy)).Status, null, ""), HttpStatusCode.OK);
        var nk = await NhatKyAsync("q=XUAT_BAO_CAO_QUAN_TRI&taiKhoan=quanly");
        Khang("BC-08 việc xuất được ghi nhật ký (định dạng, kỳ)", nk.Any(l => l.HanhDong == "XUAT_BAO_CAO_QUAN_TRI" && (l.ChiTiet ?? "").Contains("dinhDang=xlsx") && (l.ChiTiet ?? "").Contains($"tuNgay={D(HomNay.AddDays(-2))}")), string.Join(" | ", nk.Select(l => l.ChiTiet)));
        KetThuc();
    }




    [Fact]
    public async Task BC11_ChiSoLichSu_KhongDoiKhiThemPhongVaoDanhMucSauDo()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, p) = await TaoLoaiPhongRiengAsync(AuthQuanLy, TenDuyNhat("D3 BC11"), TenPhong());
        var k = await TaoKhachAsync(AuthLeTan, "0396800080");
        var nhan = await NhanPhongWalkInAsync(AuthLeTan, k, p[0], 1);
        await DocDataAsync<HotelNoSQL.Api.DTOs.Stays.CheckOutResultDto>(await GuiAsync(HttpMethod.Post, $"/api/v1/stays/{nhan.MaPhieuNhan}/{p[0]}/check-out", AuthLeTan, new { }), HttpStatusCode.OK);
        var homQua = HomNay.AddDays(-1);
        await SuaCsdlAsync(async db =>
        {
            await db.ChiTietPhieuNhans.Where(x => x.MaPhieuNhan == nhan.MaPhieuNhan).ExecuteUpdateAsync(s => s.SetProperty(x => x.NgayNhan, homQua).SetProperty(x => x.NgayTra, HomNay));
        });
        var truoc = await DocAsync<OverviewReportDto>($"{Rp}/overview?from={D(homQua)}&to={D(homQua)}");
        Khang("BC-11 (setup) hôm qua có ít nhất 1 đêm bán", truoc.KyNay.SoDemPhongBan >= 1, truoc.KyNay.SoDemPhongBan.ToString());
        await TaoPhongAsync(AuthQuanLy, TenPhong(), maLoai);
        await TaoPhongAsync(AuthQuanLy, TenPhong(), maLoai);
        var sau = await DocAsync<OverviewReportDto>($"{Rp}/overview?from={D(homQua)}&to={D(homQua)}");
        KhangBang("BC-11 số đêm bán của hôm qua không đổi", truoc.KyNay.SoDemPhongBan, sau.KyNay.SoDemPhongBan);
        KhangBang("BC-11 số đêm khả dụng của HÔM QUA không đổi khi hôm nay mới thêm phòng", truoc.KyNay.SoDemPhongKhaDung, sau.KyNay.SoDemPhongKhaDung);
        KhangBang("BC-11 công suất của hôm qua không đổi khi hôm nay mới thêm phòng", truoc.KyNay.CongSuatPhanTram, sau.KyNay.CongSuatPhanTram);
        KhangBang("BC-11 RevPAR của hôm qua không đổi khi hôm nay mới thêm phòng", truoc.KyNay.RevPar, sau.KyNay.RevPar);
        var cu = await DocAsync<OccupancyReportDto>($"{Rp}/occupancy?from={D(homQua)}&to={D(homQua)}");
        KhangBang("BC-11 báo cáo công suất cũ: tỉ lệ hôm qua không đổi", truoc.KyNay.CongSuatPhanTram, cu.TheoNgay[0].TyLePhanTram);
        KetThuc();
    }
}
