using System.Net;
using HotelNoSQL.Api.DTOs.Bookings;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class PendingBookingHoldTests : ManagerDeepBase
{
    public PendingBookingHoldTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string Url = "/api/v1/bookings";

    private static object Dat(string maKhach, string maLoai, DateOnly don, DateOnly tra, int? soKhach = null)
        => new { loaiDatPhong = "CA_NHAN", maKhach, ngayDonDuKien = don, ngayTraDuKien = tra, soKhach, phongCanDat = new[] { new { maLoai, soLuong = 1 } } };

    private Task<KetQua> ConfirmAsync(string ma) => ThuAsync(HttpMethod.Post, $"{Url}/{ma}/confirm-deposit", AuthLeTan);

    [Fact]
    public async Task CHO01_PhieuChuaCoc_KhongGiuPhong_AiCocTruocDuocGiu()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("TL CHO1", 500_000m, "TL901");
        var khachA = await TaoKhachAsync(AuthLeTan, "0388510001");
        var khachB = await TaoKhachAsync(AuthLeTan, "0388510002");
        var don = HomNay.AddDays(25);
        var tra = don.AddDays(2);

        var a = Mong("CHO-01a khách A đặt (chưa cọc)", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, Dat(khachA, maLoai, don, tra)), HttpStatusCode.Created);
        var b = Mong("CHO-01b khách B đặt cùng phòng cùng ngày khi A chưa cọc → vẫn được", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, Dat(khachB, maLoai, don, tra)), HttpStatusCode.Created);
        if (a.Status != HttpStatusCode.Created || b.Status != HttpStatusCode.Created) { KetThuc(); return; }
        var maA = a.Doc<BookingDto>()!.MaPhieuDat;
        var maB = b.Doc<BookingDto>()!.MaPhieuDat;

        Mong("CHO-01c A đặt cọc trước → được giữ phòng", await ConfirmAsync(maA), HttpStatusCode.OK);
        var loi = Mong("CHO-01d B đặt cọc sau, loại phòng chỉ có 1 phòng → bị từ chối", await ConfirmAsync(maB), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        Khang("CHO-01d", loi.Raw.Contains("TL CHO1"), "thông báo phải nêu TÊN loại phòng, không phải mã");

        var chiTietB = await ThuAsync(HttpMethod.Get, $"{Url}/{maB}", AuthLeTan);
        KhangBang("CHO-01e", "CHO_XAC_NHAN", chiTietB.Doc<BookingDto>()!.TrangThai, "phiếu B vẫn chờ (chưa nhận cọc)");

        var khachC = await TaoKhachAsync(AuthLeTan, "0388510003");
        var c = Mong("CHO-01f khách C đặt khi A đã cọc → hết phòng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, Dat(khachC, maLoai, don, tra)), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        Khang("CHO-01f", c.Raw.Contains("TL CHO1") && !c.Raw.Contains(maLoai + " "), "thông báo hết phòng dùng tên loại phòng");
        KetThuc();
    }

    [Fact]
    public async Task CHO02_PhongBiCocTruoc_TuDoiSangPhongCungLoaiConTrong()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("TL CHO2", 500_000m, "TL911", "TL912");
        var khachA = await TaoKhachAsync(AuthLeTan, "0388510011");
        var khachB = await TaoKhachAsync(AuthLeTan, "0388510012");
        var don = HomNay.AddDays(27);
        var tra = don.AddDays(1);

        var a = Mong("CHO-02a A đặt", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, Dat(khachA, maLoai, don, tra)), HttpStatusCode.Created);
        var b = Mong("CHO-02b B đặt (cùng phòng được gán vì A chưa cọc)", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, Dat(khachB, maLoai, don, tra)), HttpStatusCode.Created);
        if (a.Status != HttpStatusCode.Created || b.Status != HttpStatusCode.Created) { KetThuc(); return; }
        var maA = a.Doc<BookingDto>()!.MaPhieuDat;
        var maB = b.Doc<BookingDto>()!.MaPhieuDat;

        Mong("CHO-02c A cọc", await ConfirmAsync(maA), HttpStatusCode.OK);
        var xnB = Mong("CHO-02d B cọc sau → vẫn được vì còn phòng cùng loại", await ConfirmAsync(maB), HttpStatusCode.OK);
        if (xnB.Status == HttpStatusCode.OK)
        {
            var pa = (await ThuAsync(HttpMethod.Get, $"{Url}/{maA}", AuthLeTan)).Doc<BookingDto>()!;
            var pb = (await ThuAsync(HttpMethod.Get, $"{Url}/{maB}", AuthLeTan)).Doc<BookingDto>()!;
            Khang("CHO-02e", pa.PhongDaGiu.Single().MaPhong != pb.PhongDaGiu.Single().MaPhong, "hai phiếu đã cọc không được cùng giữ một phòng");
            KhangBang("CHO-02e", pa.PhongDaGiu.Single().DonGiaApDung, pb.PhongDaGiu.Single().DonGiaApDung, "giá giữ nguyên khi đổi sang phòng cùng loại");
        }
        KetThuc();
    }

    [Fact]
    public async Task CHO03_SoKhachVuotSucChua_BaoTruocChuyenHetPhong()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("TL CHO3", 500_000m, "TL921");
        var khachA = await TaoKhachAsync(AuthLeTan, "0388510021");
        var soDTWeb = await TaoKhachDangNhapAsync("0388510022");
        var authWeb = await DangNhapAsync(soDTWeb, "KhachDeep@2026");
        var don = HomNay.AddDays(29);
        var tra = don.AddDays(2);

        var a = Mong("CHO-03a A đặt và cọc", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, Dat(khachA, maLoai, don, tra)), HttpStatusCode.Created);
        if (a.Status == HttpStatusCode.Created) Mong("CHO-03b A cọc", await ConfirmAsync(a.Doc<BookingDto>()!.MaPhieuDat), HttpStatusCode.OK);

        Mong("CHO-03c 99 khách vào loại hết phòng → báo vượt sức chứa", await ThuAsync(HttpMethod.Post, Url, authWeb, Dat("", maLoai, don, tra, 99)), HttpStatusCode.BadRequest, "SO_KHACH_VUOT_SUC_CHUA");
        KetThuc();
    }

    [Fact]
    public async Task CHO04_KhachDatLaiDungDonChuaCoc_DungLaiDonCu_VaLuuSoKhach()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("TL CHO4", 500_000m, "TL931", "TL932");
        var soDTWeb = await TaoKhachDangNhapAsync("0388510031");
        var authWeb = await DangNhapAsync(soDTWeb, "KhachDeep@2026");
        var don = HomNay.AddDays(31);
        var tra = don.AddDays(1);

        var l1 = Mong("CHO-04a đặt lần 1 (2 khách)", await ThuAsync(HttpMethod.Post, Url, authWeb, Dat("", maLoai, don, tra, 2)), HttpStatusCode.Created);
        var l2 = Mong("CHO-04b đặt lại y hệt khi đơn trước chưa cọc", await ThuAsync(HttpMethod.Post, Url, authWeb, Dat("", maLoai, don, tra, 2)), HttpStatusCode.Created);
        if (l1.Status == HttpStatusCode.Created && l2.Status == HttpStatusCode.Created)
        {
            var p1 = l1.Doc<BookingDto>()!;
            KhangBang("CHO-04c", p1.MaPhieuDat, l2.Doc<BookingDto>()!.MaPhieuDat, "dùng lại đơn chưa cọc, không tạo đơn thứ hai");
            KhangBang("CHO-04d", 2, p1.SoKhach ?? 0, "số khách được lưu vào phiếu");
            KhangBang("CHO-04e", 1, p1.SoDem, "số đêm");
        }
        var l3 = await ThuAsync(HttpMethod.Post, Url, authWeb, Dat("", maLoai, don, tra, 1));
        if (l1.Status == HttpStatusCode.Created && l3.Status == HttpStatusCode.Created)
            Khang("CHO-04f", l3.Doc<BookingDto>()!.MaPhieuDat != l1.Doc<BookingDto>()!.MaPhieuDat, "khác số khách thì là đơn khác");
        KetThuc();
    }

    [Fact]
    public async Task CHO06_DatDoanCoSoKhach_TinhGopTheoCaPhieu_VuotThiChan()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("TL CHO6", 500_000m, "TL961", "TL962");
        var soDTWeb = await TaoKhachDangNhapAsync("0388510051");
        var authWeb = await DangNhapAsync(soDTWeb, "KhachDeep@2026");
        var don = HomNay.AddDays(33);
        var tra = don.AddDays(1);
        object Doan(int? soKhach) => new { loaiDatPhong = "DOAN", ngayDonDuKien = don, ngayTraDuKien = tra, soKhach, phongCanDat = new[] { new { maLoai, soLuong = 2 } } };

        var vuot = Mong("CHO-06a đoàn 99 khách vào 2 phòng → vượt sức chứa", await ThuAsync(HttpMethod.Post, Url, authWeb, Doan(99)), HttpStatusCode.BadRequest, "SO_KHACH_VUOT_SUC_CHUA");
        Khang("CHO-06a", vuot.Raw.Contains("soKhach"), "lỗi gắn vào trường soKhach");
        Mong("CHO-06b số khách 0 không hợp lệ", await ThuAsync(HttpMethod.Post, Url, authWeb, Doan(0)), HttpStatusCode.BadRequest, "SO_KHACH_KHONG_HOP_LE");

        var ok = Mong("CHO-06c đoàn 2 khách vào 2 phòng → được", await ThuAsync(HttpMethod.Post, Url, authWeb, Doan(2)), HttpStatusCode.Created);
        if (ok.Status == HttpStatusCode.Created)
        {
            var p = ok.Doc<BookingDto>()!;
            KhangBang("CHO-06d", 2, p.SoKhach ?? 0, "số khách của đoàn được lưu vào phiếu");
            KhangBang("CHO-06e", "DOAN", p.LoaiDatPhong, "loại đặt phòng");
        }
        KetThuc();
    }

    [Fact]
    public async Task CHO05_PhieuChuaCocQuaNgayNhan_TuHuy_KhongDungPhieuConHan()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, maPhongs) = await TaoLoaiPhongGiaAsync("TL CHO5", 500_000m, "TL951");
        var khach = await TaoKhachAsync(AuthLeTan, "0388510041");
        var cu = $"BKTU{DateTime.Now:HHmmssfff}";
        var conHan = cu + "B";
        await DocCsdlAsync(async c =>
        {
            foreach (var (ma, don) in new[] { (cu, HomNay.AddDays(-3)), (conHan, HomNay) })
            {
                c.PhieuDatPhongs.Add(new HotelNoSQL.Domain.PhieuDatPhong
                {
                    MaPhieuDat = ma, MaKhach = khach, NgayDat = DateTime.Now.AddDays(-5), NgayDonDuKien = don, NgayTraDuKien = don.AddDays(2), TienCoc = 500_000m,
                    TrangThai = HotelNoSQL.Domain.Enums.TrangThaiPhieuDat.CHO_XAC_NHAN, LoaiDatPhong = HotelNoSQL.Domain.Enums.LoaiDatPhong.CA_NHAN
                });
                c.ChiTietPhieuDats.Add(new HotelNoSQL.Domain.ChiTietPhieuDat { MaPhieuDat = ma, MaPhong = maPhongs[0], SoLuong = 1, DonGiaApDung = 500_000m, ThanhTien = 1_000_000m });
            }
            return await c.SaveChangesAsync();
        });

        var so = await DocCsdlAsync(c => HotelNoSQL.Api.Services.PhieuChoQuaHanService.DonAsync(c, HomNay, cu));
        KhangBang("CHO-05a", 1, so, "số phiếu tự hủy");
        var a = (await ThuAsync(HttpMethod.Get, $"{Url}/{cu}", AuthLeTan)).Doc<BookingDto>()!;
        KhangBang("CHO-05b", "DA_HUY", a.TrangThai, "phiếu quá hạn chưa cọc");
        KhangBang("CHO-05c", HotelNoSQL.Api.Services.PhieuChoQuaHanService.LyDo, a.LyDoHuy, "lý do hủy ghi rõ");
        var b = (await ThuAsync(HttpMethod.Get, $"{Url}/{conHan}", AuthLeTan)).Doc<BookingDto>()!;
        KhangBang("CHO-05d", "CHO_XAC_NHAN", b.TrangThai, "phiếu nhận phòng hôm nay vẫn còn hạn");
        Mong("CHO-05e đặt cọc phiếu đã hủy bị từ chối", await ConfirmAsync(cu), HttpStatusCode.Conflict);
        KetThuc();
    }
}
