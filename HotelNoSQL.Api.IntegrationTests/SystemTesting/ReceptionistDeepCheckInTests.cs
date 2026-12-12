using System.Net;
using System.Net.Http.Headers;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Guests;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistDeepCheckInTests : ReceptionistDeep2Base
{
    public ReceptionistDeepCheckInTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string UrlVangLai = "/api/v1/check-ins";

    private static object VangLai(string? maKhach, DateOnly? ngayTra, params (string Phong, int SoNguoi, string? Cccd)[] phongs)
        => new { maKhach, ngayTraDuKien = ngayTra, khach = phongs.Select(p => new { maPhong = p.Phong, soNguoi = p.SoNguoi, cccd = p.Cccd }).ToArray() };

    private Task<KetQua> VangLaiAsync(object body, AuthenticationHeaderValue? auth = null)
        => ThuAsync(HttpMethod.Post, UrlVangLai, auth ?? AuthLeTan, body);

    private static object NhanBody(int soNguoi, string? cccd, params string[] phongs)
        => new { nhanSom = false, phongNhan = phongs, khach = phongs.Select(p => new { maPhong = p, soNguoi, cccd }).ToArray() };

    private static string CccdMau(string soDT) => "0792" + soDT[2..];



    [Fact]
    public async Task LTNP02_NhanTheoPhieu_DuLieuSai_BaoDungLoiVaKhongDoiDuLieu()
    {
        await DangNhap2Async();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT NP2", 500_000m, "LT111", "LT112", "LT113", "LT114", "LT115", "LT116");
        var khach = await TaoKhachAsync(AuthLeTan, "0389100011");
        var khachKhongCccd = await TaoKhachKhongCccdAsync("0389100012");
        var khachKhac = await TaoKhachAsync(AuthLeTan, "0389100013");

        Mong("NP-02a phiếu lạ", await ThuAsync(HttpMethod.Post, UrlNhan("BK-KHONG-CO"), AuthLeTan, YeuCauNhanPhong(1, phongs[0])), HttpStatusCode.NotFound, "KHONG_TIM_THAY_DAT_PHONG");
        Mong("NP-02a2 xem thông tin phiếu lạ", await ThuAsync(HttpMethod.Get, "/api/v1/bookings/BK-KHONG-CO/check-in-info", AuthLeTan), HttpStatusCode.NotFound, "KHONG_TIM_THAY_DAT_PHONG");
        var choCoc = await TaoPhieuDatAsync(AuthLeTan, khach, maLoai, 1, HomNay, HomNay.AddDays(1));
        Mong("NP-02b phiếu chưa cọc", await ThuAsync(HttpMethod.Post, UrlNhan(choCoc.MaPhieuDat), AuthLeTan, YeuCauNhanPhong(1, choCoc.PhongDaGiu[0].MaPhong)), HttpStatusCode.Conflict, "CHUA_XAC_NHAN_COC");
        await HuyPhieuAsync(choCoc.MaPhieuDat);
        Mong("NP-02c phiếu đã hủy", await ThuAsync(HttpMethod.Post, UrlNhan(choCoc.MaPhieuDat), AuthLeTan, YeuCauNhanPhong(1, choCoc.PhongDaGiu[0].MaPhong)), HttpStatusCode.Conflict, "TRANG_THAI_KHONG_HOP_LE");
        KhangBang("NP-02c2", "DA_HUY", await TrangThaiPhieuAsync(choCoc.MaPhieuDat), "phiếu hủy vẫn DA_HUY");

        var phieu = await PhieuCocAsync(khach, maLoai, 1, 0, 1);
        var phong = phieu.PhongDaGiu[0].MaPhong;
        var phongNgoai = phongs.First(p => p != phong);
        var truoc = await AnhChupAsync(phieu.MaPhieuDat, phong, phongNgoai);
        var url = UrlNhan(phieu.MaPhieuDat);

        Mong("NP-02d không chỉ định phòng", await ThuAsync(HttpMethod.Post, url, AuthLeTan, new { phongNhan = Array.Empty<string>(), khach = Array.Empty<object>() }), HttpStatusCode.BadRequest, "THIEU_PHONG_NHAN");
        Mong("NP-02d2 phongNhan = null", await ThuAsync(HttpMethod.Post, url, AuthLeTan, raw: "{\"phongNhan\":null,\"khach\":null}"), HttpStatusCode.BadRequest, "DU_LIEU_KHONG_HOP_LE");
        Mong("NP-02d3 phòng toàn khoảng trắng", await ThuAsync(HttpMethod.Post, url, AuthLeTan, new { phongNhan = new[] { "  ", "" } }), HttpStatusCode.BadRequest, "THIEU_PHONG_NHAN");
        Mong("NP-02e phòng ngoài phiếu", await ThuAsync(HttpMethod.Post, url, AuthLeTan, YeuCauNhanPhong(1, phongNgoai)), HttpStatusCode.BadRequest, "PHONG_KHONG_THUOC_PHIEU_DAT");
        Mong("NP-02e2 phòng không tồn tại", await ThuAsync(HttpMethod.Post, url, AuthLeTan, YeuCauNhanPhong(1, "P-KHONG-CO")), HttpStatusCode.BadRequest, "PHONG_KHONG_THUOC_PHIEU_DAT");
        Mong("NP-02f số người âm", await ThuAsync(HttpMethod.Post, url, AuthLeTan, YeuCauNhanPhong(-1, phong)), HttpStatusCode.BadRequest, "SO_NGUOI_KHONG_HOP_LE");
        Mong("NP-02g vượt sức chứa (9 người)", await ThuAsync(HttpMethod.Post, url, AuthLeTan, YeuCauNhanPhong(9, phong)), HttpStatusCode.BadRequest, "VUOT_SUC_CHUA");
        Mong("NP-02g2 vượt sức chứa 1 người (4 > 2 + 1)", await ThuAsync(HttpMethod.Post, url, AuthLeTan, YeuCauNhanPhong(4, phong)), HttpStatusCode.BadRequest, "VUOT_SUC_CHUA");
        Mong("NP-02g3 số người int.Max", await ThuAsync(HttpMethod.Post, url, AuthLeTan, YeuCauNhanPhong(int.MaxValue, phong)), HttpStatusCode.BadRequest, "VUOT_SUC_CHUA");
        Mong("NP-02h CCCD quá ngắn", await ThuAsync(HttpMethod.Post, url, AuthLeTan, NhanBody(1, "12", phong)), HttpStatusCode.BadRequest, "CCCD_KHONG_HOP_LE");
        Mong("NP-02h2 CCCD có ký tự lạ", await ThuAsync(HttpMethod.Post, url, AuthLeTan, NhanBody(1, "0792 123 456", phong)), HttpStatusCode.BadRequest, "CCCD_KHONG_HOP_LE");
        Mong("NP-02h3 CCCD chứa dấu *", await ThuAsync(HttpMethod.Post, url, AuthLeTan, NhanBody(1, "********1234", phong)), HttpStatusCode.BadRequest, "CCCD_KHONG_HOP_LE");
        MongLoi4xx("NP-02h4 CCCD 21 ký tự", await ThuAsync(HttpMethod.Post, url, AuthLeTan, NhanBody(1, new string('1', 21), phong)));
        Mong("NP-02i phòng khai báo hai lần", await ThuAsync(HttpMethod.Post, url, AuthLeTan, new { phongNhan = new[] { phong }, khach = new[] { new { maPhong = phong, soNguoi = 1 }, new { maPhong = phong, soNguoi = 1 } } }), HttpStatusCode.BadRequest, "PHONG_TRUNG_LAP");
        Mong("NP-02j thông tin khách của phòng không nhận", await ThuAsync(HttpMethod.Post, url, AuthLeTan, new { phongNhan = new[] { phong }, khach = new[] { new { maPhong = phongNgoai, soNguoi = 1 } } }), HttpStatusCode.BadRequest, "PHONG_KHONG_TRONG_DANH_SACH_NHAN");
        MongLoi4xx("NP-02k body rỗng", await ThuAsync(HttpMethod.Post, url, AuthLeTan, raw: ""));
        MongLoi4xx("NP-02k2 JSON hỏng", await ThuAsync(HttpMethod.Post, url, AuthLeTan, raw: "{\"phongNhan\":["));
        MongLoi4xx("NP-02k3 phongNhan là số", await ThuAsync(HttpMethod.Post, url, AuthLeTan, raw: "{\"phongNhan\":5}"));
        MongLoi4xx("NP-02k4 lý do 501 ký tự", await ThuAsync(HttpMethod.Post, url, AuthLeTan, new { nhanSom = true, lyDo = new string('x', 501), phongNhan = new[] { phong } }));

        foreach (var tt in new[] { TinhTrangPhong.VD, TinhTrangPhong.OOO, TinhTrangPhong.OD, TinhTrangPhong.OC })
        {
            await DatTinhTrangAsync(phong, tt);
            Mong($"NP-02l phòng ở trạng thái {tt}", await ThuAsync(HttpMethod.Post, url, AuthLeTan, YeuCauNhanPhong(1, phong)), HttpStatusCode.Conflict, "PHONG_CHUA_SAN_SANG");
        }
        await DatTinhTrangAsync(phong, TinhTrangPhong.VC);
        KhangBang("NP-02m", truoc, await AnhChupAsync(phieu.MaPhieuDat, phong, phongNgoai), "sau cả chuỗi lỗi, phiếu và phòng không đổi");

        var phieuKhongCccd = await PhieuCocAsync(khachKhongCccd, maLoai, 1, 0, 1);
        var phongKc = phieuKhongCccd.PhongDaGiu[0].MaPhong;
        Mong("NP-02n khách chưa có CCCD và không khai", await ThuAsync(HttpMethod.Post, UrlNhan(phieuKhongCccd.MaPhieuDat), AuthLeTan, YeuCauNhanPhong(1, phongKc)), HttpStatusCode.BadRequest, "THIEU_CCCD");
        Mong("NP-02o CCCD thuộc khách khác", await ThuAsync(HttpMethod.Post, UrlNhan(phieuKhongCccd.MaPhieuDat), AuthLeTan, NhanBody(1, CccdMau("0389100013"), phongKc)), HttpStatusCode.Conflict, "CCCD_DA_TON_TAI");
        KhangBang("NP-02p", "DA_XAC_NHAN", await TrangThaiPhieuAsync(phieuKhongCccd.MaPhieuDat), "phiếu chưa nhận vì thiếu / trùng CCCD");
        KhangBang("NP-02p2", 0, await DemPhieuNhanAsync(phieuKhongCccd.MaPhieuDat), "không sinh phiếu nhận rác");
        var hoSo = await LayAsync<GuestDetailDto>($"/api/v1/guests/{khachKhongCccd}", AuthLeTan);
        Khang("NP-02p3", string.IsNullOrEmpty(hoSo.CCCD), "CCCD không được ghi vào hồ sơ khi nhận phòng thất bại");

        var sau3 = await PhieuCocAsync(khach, maLoai, 1, 3, 4);
        var phongS = sau3.PhongDaGiu[0].MaPhong;
        Mong("NP-02q chưa tới ngày đón, không chọn nhận sớm", await ThuAsync(HttpMethod.Post, UrlNhan(sau3.MaPhieuDat), AuthLeTan, YeuCauNhanPhong(1, phongS)), HttpStatusCode.Conflict, "CHUA_DEN_NGAY_NHAN");
        Mong("NP-02r nhận sớm thiếu lý do", await ThuAsync(HttpMethod.Post, UrlNhan(sau3.MaPhieuDat), AuthLeTan, new { nhanSom = true, phongNhan = new[] { phongS } }), HttpStatusCode.BadRequest, "THIEU_LY_DO");
        Mong("NP-02r2 nhận sớm lý do khoảng trắng", await ThuAsync(HttpMethod.Post, UrlNhan(sau3.MaPhieuDat), AuthLeTan, new { nhanSom = true, lyDo = "   ", phongNhan = new[] { phongS } }), HttpStatusCode.BadRequest, "THIEU_LY_DO");
        KhangBang("NP-02s", "DA_XAC_NHAN", await TrangThaiPhieuAsync(sau3.MaPhieuDat), "phiếu chưa tới ngày vẫn chưa nhận");

        var quaHan = await PhieuCocAsync(khach, maLoai, 1, 0, 1);
        await LuiNgayPhieuAsync(quaHan.MaPhieuDat, 5);
        Mong("NP-02t phiếu đã quá ngày trả dự kiến", await ThuAsync(HttpMethod.Post, UrlNhan(quaHan.MaPhieuDat), AuthLeTan, YeuCauNhanPhong(1, quaHan.PhongDaGiu[0].MaPhong)), HttpStatusCode.Conflict, "PHIEU_QUA_HAN_TRA");
        var info = await ThuAsync(HttpMethod.Get, $"/api/v1/bookings/{quaHan.MaPhieuDat}/check-in-info", AuthLeTan);
        if (info.Status == HttpStatusCode.OK)
        {
            var d = info.Doc<CheckInInfoDto>()!;
            KhangBang("NP-02u", false, d.NhanDuoc, "thông tin nhận phòng của phiếu quá hạn phải báo không nhận được");
            KhangBang("NP-02u2", "QUA_HAN", d.ThoiDiem, "thời điểm của phiếu quá hạn");
        }
        else Mong("NP-02u thông tin nhận phòng phiếu quá hạn", info, HttpStatusCode.OK);
        KetThuc();
    }


    [Fact]
    public async Task LTNP03_NhanTheoPhieu_ThaoTacDung_KetQuaDungVaTruyVet()
    {
        await DangNhap2Async();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT NP3", 500_000m, "LT121", "LT122", "LT123", "LT124", "LT125");
        var khach = await TaoKhachAsync(AuthLeTan, "0389100021");
        var khachMoi = await TaoKhachKhongCccdAsync("0389100022");

        var phieu = await PhieuCocAsync(khach, maLoai, 1, 0, 2);
        var phong = phieu.PhongDaGiu[0].MaPhong;
        var kq = await ThuAsync(HttpMethod.Post, UrlNhan(phieu.MaPhieuDat), AuthLeTan, new { phongNhan = new[] { phong } });
        Mong("NP-03a nhận đủ (không khai số người)", kq, HttpStatusCode.Created);
        if (kq.Status == HttpStatusCode.Created)
        {
            var r = kq.Doc<CheckInResultDto>()!;
            KhangBang("NP-03b", "DA_NHAN_PHONG", r.TrangThaiPhieuDat, "trạng thái phiếu trong kết quả");
            KhangBang("NP-03b2", phieu.MaPhieuDat, r.MaPhieuDat, "mã phiếu đặt trong kết quả");
            KhangBang("NP-03b3", 1, r.PhongDaNhan.Count, "số phòng đã nhận");
            KhangBang("NP-03b4", 2, r.PhongDaNhan[0].SoNguoi, "số người mặc định = sức chứa tiêu chuẩn");
            KhangBang("NP-03b5", "OC", r.PhongDaNhan[0].TinhTrangPhong, "phòng trong kết quả");
            KhangBang("NP-03b6", phieu.PhongDaGiu[0].DonGiaApDung, r.PhongDaNhan[0].DonGia, "đơn giá nhận phòng = đơn giá của phiếu");
            KhangBang("NP-03c", "OC", await TinhTrangAsync(phong), "phòng sau nhận");
            KhangBang("NP-03d", "DA_NHAN_PHONG", await TrangThaiPhieuAsync(phieu.MaPhieuDat), "phiếu sau nhận");
            var luot = await DocCsdlAsync(db => db.ChiTietPhieuNhans.Where(x => x.MaPhieuNhan == r.MaPhieuNhan).Select(x => new { x.MaPhong, x.SoNguoi, x.SoNguoiTieuChuanChot, x.PhuThuNguoiThemChot, x.NgayTraDuKien, x.TrangThai }).ToListAsync());
            KhangBang("NP-03e", 1, luot.Count, "một lượt ở");
            if (luot.Count == 1)
            {
                KhangBang("NP-03e2", 2, luot[0].SoNguoiTieuChuanChot, "sức chứa tiêu chuẩn được chốt");
                KhangBang("NP-03e3", 100_000m, luot[0].PhuThuNguoiThemChot, "phụ thu người thêm được chốt");
                KhangBang("NP-03e4", phieu.NgayTraDuKien, luot[0].NgayTraDuKien, "ngày trả dự kiến lấy từ phiếu");
                KhangBang("NP-03e5", TrangThaiChiTietPhieuNhan.DANG_O, luot[0].TrangThai, "trạng thái lượt");
            }
            var nk = await NhatKyAsync($"q={phieu.MaPhieuDat}");
            Khang("NP-03f", nk.Any(x => x.HanhDong == "NHAN_PHONG" && x.TaiKhoan == "letan" && (x.ChiTiet ?? "").Contains(phong)), "nhật ký NHAN_PHONG ghi phòng + người thao tác");
            var folio = await FolioAsync(r.MaPhieuNhan, phong);
            KhangBang("NP-03g", phieu.PhongDaGiu[0].DonGiaApDung, folio.TongHopFolio.TienPhong, "folio ngay sau nhận = 1 đêm theo giá phiếu");
            KhangBang("NP-03g2", 0m, folio.TongHopFolio.PhuThu, "2 người trong phòng tiêu chuẩn 2: không phụ thu");
            KhangBang("NP-03g3", phieu.TienCoc, folio.TongHopFolio.TienDaCoc, "folio ghi tiền cọc đã thu");
            Mong("NP-03h nhận lại cùng phiếu", await ThuAsync(HttpMethod.Post, UrlNhan(phieu.MaPhieuDat), AuthLeTan, YeuCauNhanPhong(1, phong)), HttpStatusCode.Conflict, "TRANG_THAI_KHONG_HOP_LE");
            KhangBang("NP-03h2", 1, await DemPhieuNhanAsync(phieu.MaPhieuDat), "nhận lại không sinh phiếu nhận thứ hai");
        }

        var phieuMoi = await PhieuCocAsync(khachMoi, maLoai, 1, 0, 1);
        const string soCccd = "079300112233";
        var kq2 = await ThuAsync(HttpMethod.Post, UrlNhan(phieuMoi.MaPhieuDat), AuthLeTan, NhanBody(1, soCccd, phieuMoi.PhongDaGiu[0].MaPhong));
        Mong("NP-03i nhận kèm CCCD mới", kq2, HttpStatusCode.Created);
        if (kq2.Status == HttpStatusCode.Created)
        {
            var hoSo = await LayAsync<GuestDetailDto>($"/api/v1/guests/{khachMoi}", AuthLeTan);
            KhangBang("NP-03j", soCccd, hoSo.CCCD, "hồ sơ khách nhận CCCD khai lúc nhận phòng");
            var nk = await NhatKyAsync($"q={khachMoi}");
            var dong = nk.FirstOrDefault(x => x.HanhDong == "CAP_NHAT_CCCD_KHI_NHAN_PHONG");
            Khang("NP-03k", dong is not null, "có nhật ký CAP_NHAT_CCCD_KHI_NHAN_PHONG");
            Khang("NP-03k2", dong is null || !(dong.ChiTiet ?? "").Contains(soCccd), "nhật ký không ghi CCCD đầy đủ");
        }

        var phieuCo = await PhieuCocAsync(khach, maLoai, 1, 0, 1);
        var kq3 = await ThuAsync(HttpMethod.Post, UrlNhan(phieuCo.MaPhieuDat), AuthLeTan, NhanBody(1, "999988887777", phieuCo.PhongDaGiu[0].MaPhong));
        Mong("NP-03l nhận khi hồ sơ đã có CCCD", kq3, HttpStatusCode.Created);
        var hoSoCu = await LayAsync<GuestDetailDto>($"/api/v1/guests/{khach}", AuthLeTan);
        KhangBang("NP-03m", CccdMau("0389100021"), hoSoCu.CCCD, "CCCD gõ ở màn nhận phòng không được ghi đè CCCD sẵn có");

        var tre = await PhieuCocAsync(khach, maLoai, 1, 0, 3);
        await LuiNgayPhieuAsync(tre.MaPhieuDat, 1);
        var phongT = tre.PhongDaGiu[0].MaPhong;
        var infoTre = await ThuAsync(HttpMethod.Get, $"/api/v1/bookings/{tre.MaPhieuDat}/check-in-info", AuthLeTan);
        if (infoTre.Status == HttpStatusCode.OK) KhangBang("NP-03n", "TRE", infoTre.Doc<CheckInInfoDto>()!.ThoiDiem, "khách đến trễ 1 ngày");
        var kqTre = await ThuAsync(HttpMethod.Post, UrlNhan(tre.MaPhieuDat), AuthLeTan, YeuCauNhanPhong(1, phongT));
        Mong("NP-03o khách đến trễ vẫn nhận được", kqTre, HttpStatusCode.Created);
        KetThuc();
    }


    [Fact]
    public async Task LTNP04_DoanNhanRaiRac_PhieuChiHoanTatKhiNhanDuPhong()
    {
        await DangNhap2Async();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("LT NP4", 500_000m, "LT131", "LT132", "LT133");
        var khach = await TaoKhachAsync(AuthLeTan, "0389100031");
        var phieu = await PhieuCocAsync(khach, maLoai, 2, 0, 2);
        var a = phieu.PhongDaGiu[0].MaPhong;
        var b = phieu.PhongDaGiu[1].MaPhong;
        KhangBang("NP-04a", 2, phieu.PhongDaGiu.Count, "phiếu đoàn giữ 2 phòng");

        var k1 = await ThuAsync(HttpMethod.Post, UrlNhan(phieu.MaPhieuDat), AuthLeTan, YeuCauNhanPhong(2, a));
        Mong("NP-04b nhận phòng thứ nhất", k1, HttpStatusCode.Created);
        string pn = "";
        if (k1.Status == HttpStatusCode.Created)
        {
            var r = k1.Doc<CheckInResultDto>()!;
            pn = r.MaPhieuNhan;
            KhangBang("NP-04c", "DA_XAC_NHAN", r.TrangThaiPhieuDat, "mới nhận 1/2 phòng, phiếu chưa hoàn tất");
            KhangBang("NP-04c2", "DA_XAC_NHAN", await TrangThaiPhieuAsync(phieu.MaPhieuDat), "phiếu trong CSDL");
            KhangBang("NP-04c3", "OC", await TinhTrangAsync(a), "phòng đã nhận");
            KhangBang("NP-04c4", "VC", await TinhTrangAsync(b), "phòng chưa nhận vẫn trống");
        }
        var info = await ThuAsync(HttpMethod.Get, $"/api/v1/bookings/{phieu.MaPhieuDat}/check-in-info", AuthLeTan);
        if (info.Status == HttpStatusCode.OK)
        {
            var d = info.Doc<CheckInInfoDto>()!;
            KhangBang("NP-04d", true, d.Phong.Single(x => x.MaPhong == a).DaNhan, "thông tin: phòng A đã nhận");
            KhangBang("NP-04d2", false, d.Phong.Single(x => x.MaPhong == b).DaNhan, "thông tin: phòng B chưa nhận");
            KhangBang("NP-04d3", true, d.Phong.Single(x => x.MaPhong == b).NhanDuoc, "phòng B nhận được");
            KhangBang("NP-04d4", pn, d.MaPhieuNhan, "phiếu nhận hiện có");
            KhangBang("NP-04d5", true, d.NhanDuoc, "phiếu vẫn nhận được tiếp");
        }
        Mong("NP-04e nhận lại phòng A", await ThuAsync(HttpMethod.Post, UrlNhan(phieu.MaPhieuDat), AuthLeTan, YeuCauNhanPhong(2, a)), HttpStatusCode.Conflict, "PHONG_DA_NHAN");
        Mong("NP-04e2 nhận A và B cùng lúc khi A đã nhận", await ThuAsync(HttpMethod.Post, UrlNhan(phieu.MaPhieuDat), AuthLeTan, YeuCauNhanPhong(2, a, b)), HttpStatusCode.Conflict, "PHONG_DA_NHAN");
        KhangBang("NP-04e3", "VC", await TinhTrangAsync(b), "nhận kèm phòng đã nhận bị từ chối trọn gói, B không đổi");

        var k2 = await ThuAsync(HttpMethod.Post, UrlNhan(phieu.MaPhieuDat), AuthLeTan2, YeuCauNhanPhong(2, b));
        Mong("NP-04f nhận phòng thứ hai (lễ tân khác)", k2, HttpStatusCode.Created);
        if (k2.Status == HttpStatusCode.Created)
        {
            var r = k2.Doc<CheckInResultDto>()!;
            KhangBang("NP-04g", "DA_NHAN_PHONG", r.TrangThaiPhieuDat, "nhận đủ → phiếu hoàn tất");
            KhangBang("NP-04g2", pn, r.MaPhieuNhan, "cùng một phiếu nhận");
            KhangBang("NP-04g3", "Đặng Thị Thu (NV05)", r.NguoiThucHien, "người thực hiện lần hai (họ tên + mã NV, không phải tên đăng nhập)");
        }
        KhangBang("NP-04h", 1, await DemPhieuNhanAsync(phieu.MaPhieuDat), "chỉ một phiếu nhận");
        KhangBang("NP-04h2", 2, await DocCsdlAsync(db => db.ChiTietPhieuNhans.CountAsync(x => x.MaPhieuNhan == pn)), "hai lượt ở");
        var nk = await NhatKyAsync($"q={phieu.MaPhieuDat}");
        KhangBang("NP-04i", 2, nk.Count(x => x.HanhDong == "NHAN_PHONG" && x.KetQua == "THANH_CONG"), "hai dòng nhật ký nhận phòng thành công");
        KetThuc();
    }


    [Fact]
    public async Task LTNP05_NhanSom_LyDoGiaVaNgayDon()
    {
        await DangNhap2Async();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("LT NP5", 500_000m, "LT141");
        var (maLoai2, _) = await TaoLoaiPhongGiaAsync("LT NP5B", 500_000m, "LT142");
        var khach = await TaoKhachAsync(AuthLeTan, "0389100041");

        var p = await PhieuCocAsync(khach, maLoai, 1, 2, 4);
        var phong = p.PhongDaGiu[0].MaPhong;
        Mong("NP-05a không bật nhận sớm", await ThuAsync(HttpMethod.Post, UrlNhan(p.MaPhieuDat), AuthLeTan, YeuCauNhanPhong(1, phong)), HttpStatusCode.Conflict, "CHUA_DEN_NGAY_NHAN");
        Mong("NP-05b thiếu lý do", await ThuAsync(HttpMethod.Post, UrlNhan(p.MaPhieuDat), AuthLeTan, new { nhanSom = true, phongNhan = new[] { phong } }), HttpStatusCode.BadRequest, "THIEU_LY_DO");
        var kq = await ThuAsync(HttpMethod.Post, UrlNhan(p.MaPhieuDat), AuthLeTan, new { nhanSom = true, lyDo = "Khách bay sớm LTNP05", phongNhan = new[] { phong }, khach = new[] { new { maPhong = phong, soNguoi = 1 } } });
        Mong("NP-05c nhận sớm đủ điều kiện", kq, HttpStatusCode.Created);
        if (kq.Status == HttpStatusCode.Created)
        {
            var sau = await LayAsync<BookingDto>($"/api/v1/bookings/{p.MaPhieuDat}", AuthQuanLy);
            KhangBang("NP-05d", HomNay, sau.NgayDonDuKien, "ngày đón dời về hôm nay");
            Khang("NP-05d2", sau.TongTienDuKien > p.TongTienDuKien, $"nhận sớm 2 đêm thì tiền phòng tăng (trước {p.TongTienDuKien}, sau {sau.TongTienDuKien})");
            KhangBang("NP-05d3", sau.PhongDaGiu.Sum(x => x.ThanhTien), sau.TongTienDuKien, "tổng tiền = tổng các phòng sau khi tính lại");
            KhangBang("NP-05d4", p.NgayTraDuKien, sau.NgayTraDuKien, "ngày trả không đổi");
            KhangBang("NP-05e", "DA_NHAN_PHONG", sau.TrangThai, "trạng thái sau nhận sớm");
            var nk = await NhatKyAsync($"q={p.MaPhieuDat}");
            var dong = nk.FirstOrDefault(x => x.HanhDong == "NHAN_PHONG_SOM");
            Khang("NP-05f", dong is not null && (dong.ChiTiet ?? "").Contains("Khách bay sớm LTNP05"), "nhật ký NHAN_PHONG_SOM ghi lý do");
            var folio = await FolioAsync(kq.Doc<CheckInResultDto>()!.MaPhieuNhan, phong);
            Khang("NP-05g", folio.TongHopFolio.TienPhong > 0 && folio.TongHopFolio.TienPhong <= sau.TongTienDuKien, "folio hợp lý sau nhận sớm");
        }

        var phieuHomNay = await PhieuCocAsync(khach, maLoai2, 1, 0, 1);
        var phieuSau = await PhieuCocAsync(khach, maLoai2, 1, 2, 3);
        var phongSau = phieuSau.PhongDaGiu[0].MaPhong;
        KhangBang("NP-05h", phieuHomNay.PhongDaGiu[0].MaPhong, phongSau, "loại chỉ có 1 phòng → hai phiếu cùng phòng");
        Mong("NP-05i nhận sớm vào phòng còn có khách đặt hôm nay", await ThuAsync(HttpMethod.Post, UrlNhan(phieuSau.MaPhieuDat), AuthLeTan,
            new { nhanSom = true, lyDo = "Sớm", phongNhan = new[] { phongSau }, khach = new[] { new { maPhong = phongSau, soNguoi = 1 } } }), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        KhangBang("NP-05j", "DA_XAC_NHAN", await TrangThaiPhieuAsync(phieuSau.MaPhieuDat), "nhận sớm thất bại thì phiếu không đổi");
        var sauThatBai = await LayAsync<BookingDto>($"/api/v1/bookings/{phieuSau.MaPhieuDat}", AuthQuanLy);
        KhangBang("NP-05k", phieuSau.NgayDonDuKien, sauThatBai.NgayDonDuKien, "ngày đón không bị dời khi nhận sớm thất bại");
        KhangBang("NP-05k2", phieuSau.TongTienDuKien, sauThatBai.TongTienDuKien, "tiền không đổi khi nhận sớm thất bại");
        KetThuc();
    }


    [Fact]
    public async Task LTNP06_VangLai_DuLieuSai_BaoDungLoiVaKhongDoiDuLieu()
    {
        await DangNhap2Async();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT NP6", 500_000m, "LT151", "LT152", "LT153", "LT154", "LT155", "LT156");
        var khach = await TaoKhachAsync(AuthLeTan, "0389100051");
        var khachKhongCccd = await TaoKhachKhongCccdAsync("0389100052");
        var tra = HomNay.AddDays(1);
        var p = phongs;

        Mong("NP-06a thiếu khách", await VangLaiAsync(VangLai(null, tra, (p[0], 1, null))), HttpStatusCode.BadRequest, "DU_LIEU_KHONG_HOP_LE");
        Mong("NP-06a2 khách toàn khoảng trắng", await VangLaiAsync(VangLai("   ", tra, (p[0], 1, null))), HttpStatusCode.BadRequest, "THIEU_MA_KHACH");
        Mong("NP-06b khách không tồn tại", await VangLaiAsync(VangLai("KH-KHONG-CO", tra, (p[0], 1, null))), HttpStatusCode.NotFound, "KHONG_TIM_THAY_KHACH_HANG");
        Mong("NP-06c không có phòng", await VangLaiAsync(VangLai(khach, tra)), HttpStatusCode.BadRequest, "THIEU_PHONG_NHAN");
        Mong("NP-06c2 khach = null", await ThuAsync(HttpMethod.Post, UrlVangLai, AuthLeTan, raw: $"{{\"maKhach\":\"{khach}\",\"ngayTraDuKien\":\"{tra:yyyy-MM-dd}\",\"khach\":null}}"), HttpStatusCode.BadRequest, "DU_LIEU_KHONG_HOP_LE");
        Mong("NP-06d phòng trùng lặp", await VangLaiAsync(VangLai(khach, tra, (p[0], 1, null), (p[0], 1, null))), HttpStatusCode.BadRequest, "PHONG_TRUNG_LAP");
        Mong("NP-06e phòng không tồn tại", await VangLaiAsync(VangLai(khach, tra, ("P-KHONG-CO", 1, null))), HttpStatusCode.NotFound, "KHONG_TIM_THAY_PHONG");
        Mong("NP-06f thiếu ngày trả", await VangLaiAsync(VangLai(khach, null, (p[0], 1, null))), HttpStatusCode.BadRequest, "THIEU_NGAY_TRA");
        Mong("NP-06g ngày trả là hôm nay", await VangLaiAsync(VangLai(khach, HomNay, (p[0], 1, null))), HttpStatusCode.BadRequest, "NGAY_TRA_KHONG_HOP_LE");
        Mong("NP-06g2 ngày trả quá khứ", await VangLaiAsync(VangLai(khach, HomNay.AddDays(-3), (p[0], 1, null))), HttpStatusCode.BadRequest, "NGAY_TRA_KHONG_HOP_LE");
        Mong("NP-06h ở quá 90 đêm", await VangLaiAsync(VangLai(khach, HomNay.AddDays(91), (p[0], 1, null))), HttpStatusCode.BadRequest, "SO_DEM_QUA_DAI");
        MongLoi4xx("NP-06i ngày sai định dạng", await ThuAsync(HttpMethod.Post, UrlVangLai, AuthLeTan, raw: $"{{\"maKhach\":\"{khach}\",\"ngayTraDuKien\":\"2026-13-45\",\"khach\":[{{\"maPhong\":\"{p[0]}\",\"soNguoi\":1}}]}}"));
        MongLoi4xx("NP-06j body rỗng", await ThuAsync(HttpMethod.Post, UrlVangLai, AuthLeTan, raw: ""));
        MongLoi4xx("NP-06j2 JSON hỏng", await ThuAsync(HttpMethod.Post, UrlVangLai, AuthLeTan, raw: "{\"maKhach\":"));
        Mong("NP-06k vượt sức chứa (4 người, tối đa 3)", await VangLaiAsync(VangLai(khach, tra, (p[0], 4, null))), HttpStatusCode.BadRequest, "VUOT_SUC_CHUA");
        Mong("NP-06k2 số người âm", await VangLaiAsync(VangLai(khach, tra, (p[0], -2, null))), HttpStatusCode.BadRequest, "SO_NGUOI_KHONG_HOP_LE");
        Mong("NP-06l khách chưa có CCCD và không khai", await VangLaiAsync(VangLai(khachKhongCccd, tra, (p[0], 1, null))), HttpStatusCode.BadRequest, "THIEU_CCCD");
        Mong("NP-06l2 CCCD ngắn", await VangLaiAsync(VangLai(khachKhongCccd, tra, (p[0], 1, "123"))), HttpStatusCode.BadRequest, "CCCD_KHONG_HOP_LE");
        Mong("NP-06l3 CCCD thuộc khách khác", await VangLaiAsync(VangLai(khachKhongCccd, tra, (p[0], 1, CccdMau("0389100051")))), HttpStatusCode.Conflict, "CCCD_DA_TON_TAI");

        var dich = new (string Ten, TinhTrangPhong Tt, string Ma)[]
        {
            ("bẩn", TinhTrangPhong.VD, "PHONG_CHUA_SAN_SANG"), ("bảo trì", TinhTrangPhong.OOO, "PHONG_CHUA_SAN_SANG"),
            ("có khách cần dọn", TinhTrangPhong.OD, "PHONG_CHUA_SAN_SANG"), ("có khách", TinhTrangPhong.OC, "PHONG_CHUA_SAN_SANG")
        };
        for (var i = 0; i < dich.Length; i++)
        {
            await DatTinhTrangAsync(p[i + 1], dich[i].Tt);
            Mong($"NP-06m phòng {dich[i].Ten}", await VangLaiAsync(VangLai(khach, tra, (p[i + 1], 1, null))), HttpStatusCode.Conflict, dich[i].Ma);
        }

        var giu = await TaoPhieuDatAsync(AuthLeTan, khach, maLoai, 1, HomNay, HomNay.AddDays(1));
        await XacNhanCocAsync(AuthLeTan, giu.MaPhieuDat);
        var phongGiu = giu.PhongDaGiu[0].MaPhong;
        if (await TinhTrangAsync(phongGiu) == "VC")
            Mong("NP-06n phòng đã giữ cho phiếu hôm nay", await VangLaiAsync(VangLai(khach, tra, (phongGiu, 1, null))), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");

        await DatTinhTrangAsync(p[1], TinhTrangPhong.VD);
        var truoc = await DemPhieuNhanCuaKhachAsync(khach);
        var tot = p.First(x => x != phongGiu && x != p[1] && x != p[2] && x != p[3] && x != p[4]);
        Mong("NP-06o hai phòng, một phòng bẩn", await VangLaiAsync(VangLai(khach, tra, (tot, 1, null), (p[1], 1, null))), HttpStatusCode.Conflict, "PHONG_CHUA_SAN_SANG");
        KhangBang("NP-06o2", "VC", await TinhTrangAsync(tot), "phòng tốt không bị nhận một nửa");
        KhangBang("NP-06o3", truoc, await DemPhieuNhanCuaKhachAsync(khach), "không sinh phiếu nhận rác");
        KhangBang("NP-06o4", 0, await DemLuotDangOAsync(tot), "không có lượt ở rác");
        KetThuc();
    }


    [Fact]
    public async Task LTNP07_VangLai_ThaoTacDung_PhongGiaPhuThu()
    {
        await DangNhap2Async();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT NP7", 500_000m, "LT161", "LT162", "LT163");
        var khach = await TaoKhachAsync(AuthLeTan, "0389100061");
        var ngayTra = HomNay.AddDays(3);

        var kq = await VangLaiAsync(VangLai(khach, ngayTra, (phongs[0], 3, null), (phongs[1], 1, null)));
        Mong("NP-07a nhận 2 phòng cùng lúc (3 người + 1 người)", kq, HttpStatusCode.Created);
        if (kq.Status == HttpStatusCode.Created)
        {
            var r = kq.Doc<CheckInResultDto>()!;
            Khang("NP-07b", r.MaPhieuDat is null && r.TrangThaiPhieuDat is null, "khách vãng lai không có phiếu đặt");
            KhangBang("NP-07b2", 2, r.PhongDaNhan.Count, "số phòng đã nhận");
            KhangBang("NP-07b3", "Trần Thị Tân (NV02)", r.NguoiThucHien, "người thực hiện (họ tên + mã NV, không phải tên đăng nhập)");
            foreach (var ph in new[] { phongs[0], phongs[1] }) KhangBang($"NP-07c {ph}", "OC", await TinhTrangAsync(ph), "phòng sau nhận");
            KhangBang("NP-07c3", "VC", await TinhTrangAsync(phongs[2]), "phòng không nhận vẫn trống");
            var luot = await DocCsdlAsync(db => db.ChiTietPhieuNhans.Where(x => x.MaPhieuNhan == r.MaPhieuNhan).OrderBy(x => x.MaPhong).Select(x => new { x.MaPhong, x.SoNguoi, x.DonGia, x.NgayTraDuKien }).ToListAsync());
            KhangBang("NP-07d", 2, luot.Count, "hai lượt ở cùng một phiếu nhận");
            Khang("NP-07d2", luot.All(x => x.NgayTraDuKien == ngayTra), "ngày trả dự kiến lưu đúng");
            Khang("NP-07d3", luot.All(x => x.DonGia == 500_000m), "đơn giá = bảng giá loại phòng");
            var f1 = await FolioAsync(r.MaPhieuNhan, phongs[0]);
            KhangBang("NP-07e", 1_000_000m, f1.TongHopFolio.TienPhong, "tiền phòng 2 phòng × 1 đêm (đến hôm nay)");
            KhangBang("NP-07e2", 100_000m, f1.TongHopFolio.PhuThu, "phụ thu 1 người vượt tiêu chuẩn");
            KhangBang("NP-07e3", 0m, f1.TongHopFolio.TienDaCoc, "vãng lai không có cọc");
            KhangBang("NP-07e4", 1_100_000m, f1.TongHopFolio.ConPhaiThu, "còn phải thu");
            Khang("NP-07f", await DocCsdlAsync(db => db.PhieuNhanPhongs.AnyAsync(x => x.MaPhieuNhan == r.MaPhieuNhan && x.MaPhieuDat == null && x.MaKhach == khach)), "phiếu nhận gắn đúng khách, không gắn phiếu đặt");
            var dangO = await LayAsync<List<StaySummaryDto>>($"/api/v1/stays?maPhong={phongs[0]}", AuthLeTan);
            Khang("NP-07g", dangO.Any(x => x.MaPhieuNhan == r.MaPhieuNhan && x.NgayTraDuKien == ngayTra && x.MaKhach == khach), "danh sách đang ở có lượt vãng lai với ngày trả dự kiến");
        }

        var (maLoaiG, phongG) = await TaoLoaiPhongGiaAsync("LT NP7G", 800_000m, "LT164");
        var khachG = await TaoKhachAsync(AuthLeTan, "0389100062");
        var kqG = await VangLaiAsync(VangLai(khachG, HomNay.AddDays(1), (phongG[0], 2, null)));
        Mong("NP-07h loại phòng giá khác", kqG, HttpStatusCode.Created);
        if (kqG.Status == HttpStatusCode.Created)
            KhangBang("NP-07i", 800_000m, kqG.Doc<CheckInResultDto>()!.PhongDaNhan[0].DonGia, "đơn giá theo loại phòng");
        KetThuc();
    }


    [Fact]
    public async Task LTNP08_VangLai_PhongCoPhieuDatNhungNgaySau_KhongDuocDatTrung()
    {
        await DangNhap2Async();
        var (loaiA, phongA) = await TaoLoaiPhongGiaAsync("LT NP8A", 500_000m, "LT171");
        var (loaiB, phongB) = await TaoLoaiPhongGiaAsync("LT NP8B", 500_000m, "LT172");
        var (loaiC, phongC) = await TaoLoaiPhongGiaAsync("LT NP8C", 500_000m, "LT173");
        var chu = await TaoKhachAsync(AuthLeTan, "0389100071");
        var vl1 = await TaoKhachAsync(AuthLeTan, "0389100072");
        var vl2 = await TaoKhachAsync(AuthLeTan, "0389100073");
        var vl3 = await TaoKhachAsync(AuthLeTan, "0389100074");

        var pa = await PhieuCocAsync(chu, loaiA, 1, 2, 3);
        var kqA = await VangLaiAsync(VangLai(vl1, HomNay.AddDays(4), (phongA[0], 1, null)));
        Mong("NP-08a vãng lai ở tới +4 trong khi phiếu đặt đón +2", kqA, HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        if (kqA.Status == HttpStatusCode.Created)
            Loi.Add($"[NP-08a2] phòng {phongA[0]} vừa nhận khách vãng lai ở tới {HomNay.AddDays(4):dd/MM} trong khi phiếu {pa.MaPhieuDat} đã giữ phòng từ {HomNay.AddDays(2):dd/MM}: ĐẶT TRÙNG PHÒNG");

        var pb = await TaoPhieuDatAsync(AuthLeTan, chu, loaiB, 1, HomNay.AddDays(1), HomNay.AddDays(2));
        await XacNhanCocAsync(AuthLeTan, pb.MaPhieuDat);
        Mong("NP-08b phiếu đã cọc đón ngày mai giữ phòng", await VangLaiAsync(VangLai(vl2, HomNay.AddDays(3), (phongB[0], 1, null))), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");

        var pc = await PhieuCocAsync(chu, loaiC, 1, 2, 3);
        Mong("NP-08c vãng lai trả đúng ngày phiếu đặt đón", await VangLaiAsync(VangLai(vl3, HomNay.AddDays(2), (phongC[0], 1, null))), HttpStatusCode.Created);
        KhangBang("NP-08d", "DA_XAC_NHAN", await TrangThaiPhieuAsync(pc.MaPhieuDat), "phiếu đặt không bị ảnh hưởng");
        KetThuc();
    }


    [Fact]
    public async Task LTNP09_DongThoi_ChiMotNguoiNhanDuocCungPhieuCungPhong()
    {
        await DangNhap2Async();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT NP9", 500_000m, "LT181", "LT182");
        var khach = await TaoKhachAsync(AuthLeTan, "0389100081");

        var phieu = await PhieuCocAsync(khach, maLoai, 1, 0, 1);
        var phong = phieu.PhongDaGiu[0].MaPhong;
        var kq = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Post, UrlNhan(phieu.MaPhieuDat), i % 2 == 0 ? AuthLeTan : AuthLeTan2, YeuCauNhanPhong(1, phong)));
        KhangBang("NP-09a", 1, kq.Count(x => x.Status == HttpStatusCode.Created), "đúng 1 lần nhận thành công\n" + MoTa(kq));
        Khang("NP-09a2", kq.All(x => (int)x.Status < 500), "không lỗi 500\n" + MoTa(kq));
        Khang("NP-09a3", kq.Where(x => x.Status != HttpStatusCode.Created).All(x => x.Status == HttpStatusCode.Conflict), "các lần còn lại phải là 409\n" + MoTa(kq));
        KhangBang("NP-09b", 1, await DemPhieuNhanAsync(phieu.MaPhieuDat), "chỉ một phiếu nhận");
        KhangBang("NP-09b2", 1, await DemLuotDangOAsync(phong), "chỉ một lượt ở trong phòng");

        var khachs = new List<string>();
        for (var i = 0; i < 6; i++) khachs.Add(await TaoKhachAsync(AuthLeTan, $"038910009{i}"));
        var phongV = phongs.First(x => x != phong);
        var kqV = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Post, UrlVangLai, i % 2 == 0 ? AuthLeTan : AuthLeTan2, VangLai(khachs[i], HomNay.AddDays(1), (phongV, 1, null))));
        KhangBang("NP-09c", 1, kqV.Count(x => x.Status == HttpStatusCode.Created), "đúng 1 khách vãng lai vào được phòng\n" + MoTa(kqV));
        Khang("NP-09c2", kqV.All(x => (int)x.Status < 500), "không lỗi 500\n" + MoTa(kqV));
        KhangBang("NP-09d", 1, await DemLuotDangOAsync(phongV), "phòng chỉ có một lượt ở");
        KhangBang("NP-09d2", "OC", await TinhTrangAsync(phongV), "phòng có khách");
        KetThuc();
    }


    [Fact]
    public async Task LTNP10_ThongTinNhanPhong_KhopDuLieuVaChoPhepQuyetDinh()
    {
        await DangNhap2Async();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("LT NP10", 500_000m, "LT191", "LT192", "LT193", "LT194");
        var khach = await TaoKhachAsync(AuthLeTan, "0389100101");
        var khachKhongCccd = await TaoKhachKhongCccdAsync("0389100102");

        var cho = await TaoPhieuDatAsync(AuthLeTan, khach, maLoai, 1, HomNay, HomNay.AddDays(2));
        var rCho = await ThuAsync(HttpMethod.Get, $"/api/v1/bookings/{cho.MaPhieuDat}/check-in-info", AuthLeTan);
        Mong("NP-10a phiếu chờ cọc", rCho, HttpStatusCode.OK);
        if (rCho.Status == HttpStatusCode.OK)
        {
            var d = rCho.Doc<CheckInInfoDto>()!;
            KhangBang("NP-10b", false, d.NhanDuoc, "chờ cọc: không nhận được");
            Khang("NP-10b2", !string.IsNullOrWhiteSpace(d.LyDoKhongNhanDuoc), "chờ cọc: phải nêu lý do");
            KhangBang("NP-10b3", false, d.DaThuCoc, "chưa thu cọc");
            KhangBang("NP-10b4", 2, d.SoDem, "số đêm");
            KhangBang("NP-10b5", cho.TongTienDuKien, d.TongTienDuKien, "tổng tiền dự kiến");
            KhangBang("NP-10b6", cho.TongTienDuKien, d.ConLaiDuKien, "chưa cọc → còn lại = cả tổng");
            KhangBang("NP-10b7", khach, d.MaKhach, "đúng khách");
            KhangBang("NP-10b8", "DUNG_NGAY", d.ThoiDiem, "đón hôm nay");
        }

        var coc = await PhieuCocAsync(khachKhongCccd, maLoai, 1, 0, 2);
        var phongCoc = coc.PhongDaGiu[0].MaPhong;
        await DatTinhTrangAsync(phongCoc, TinhTrangPhong.VD);
        var rCoc = await ThuAsync(HttpMethod.Get, $"/api/v1/bookings/{coc.MaPhieuDat}/check-in-info", AuthLeTan);
        if (rCoc.Status == HttpStatusCode.OK)
        {
            var d = rCoc.Doc<CheckInInfoDto>()!;
            KhangBang("NP-10c", true, d.ThieuCccd, "khách chưa có giấy tờ");
            Khang("NP-10c2", d.CanhBao.Any(x => x.Contains("giấy tờ")), "cảnh báo thiếu giấy tờ");
            KhangBang("NP-10c3", false, d.NhanDuoc, "phòng bẩn: không nhận được");
            var ph = d.Phong.Single(x => x.MaPhong == phongCoc);
            KhangBang("NP-10c4", "VD", ph.TinhTrang, "tình trạng phòng");
            Khang("NP-10c5", !string.IsNullOrWhiteSpace(ph.LyDoKhongNhanDuoc), "phòng bẩn: phải nêu lý do");
            KhangBang("NP-10c6", 2, ph.SucChuaTieuChuan, "sức chứa tiêu chuẩn");
            KhangBang("NP-10c7", 3, ph.SucChuaToiDa, "sức chứa tối đa");
            KhangBang("NP-10c8", true, d.DaThuCoc, "đã thu cọc");
            KhangBang("NP-10c9", coc.TongTienDuKien - coc.TienCoc, d.ConLaiDuKien, "còn lại = tổng − cọc");
        }
        else Mong("NP-10c phiếu đã cọc", rCoc, HttpStatusCode.OK);
        await DatTinhTrangAsync(phongCoc, TinhTrangPhong.VC);

        var phieuCo = await PhieuCocAsync(khach, maLoai, 1, 0, 1);
        var rCo = await ThuAsync(HttpMethod.Get, $"/api/v1/bookings/{phieuCo.MaPhieuDat}/check-in-info", AuthLeTan);
        if (rCo.Status == HttpStatusCode.OK)
        {
            var d = rCo.Doc<CheckInInfoDto>()!;
            KhangBang("NP-10d", false, d.ThieuCccd, "khách đã có giấy tờ");
            var day = CccdMau("0389100101");
            Khang("NP-10d2", d.CccdDaCo is not null && d.CccdDaCo.EndsWith(day[^4..]) && !d.CccdDaCo.Contains(day), $"CCCD phải được che, thực tế '{d.CccdDaCo}'");
            Khang("NP-10d3", !rCo.Raw.Contains(day), "phản hồi không chứa CCCD đầy đủ");
            KhangBang("NP-10d4", true, d.NhanDuoc, "phòng sạch: nhận được");
        }

        var som = await PhieuCocAsync(khach, maLoai, 1, 3, 4);
        var rSom = await ThuAsync(HttpMethod.Get, $"/api/v1/bookings/{som.MaPhieuDat}/check-in-info", AuthLeTan);
        if (rSom.Status == HttpStatusCode.OK)
        {
            var d = rSom.Doc<CheckInInfoDto>()!;
            KhangBang("NP-10e", "SOM", d.ThoiDiem, "đón sau 3 ngày");
            Khang("NP-10e2", d.CanhBao.Any(x => x.Contains("SỚM")), "có cảnh báo khách đến sớm");
        }
        KetThuc();
    }


    [Fact]
    public async Task LTNP11_NguoiOThem_PhuThuDungVaDuocChotLucNhan()
    {
        await DangNhap2Async();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("LT NP11", 500_000m, "LT201", "LT202");
        var khach = await TaoKhachAsync(AuthLeTan, "0389100111");

        var phieu = await PhieuCocAsync(khach, maLoai, 1, 0, 2);
        var phong = phieu.PhongDaGiu[0].MaPhong;
        var r = await NhanTheoPhieuAsync(phieu.MaPhieuDat, 3, phong);
        var folio = await FolioAsync(r.MaPhieuNhan, phong);
        KhangBang("NP-11a", 100_000m, folio.TongHopFolio.PhuThu, "3 người trong phòng tiêu chuẩn 2 → phụ thu 1 người × 1 đêm");
        Khang("NP-11a2", folio.ChiTiet.Any(x => x.LoaiKhoanMuc == "PHU_THU" && x.ThanhTien == 100_000m), "có dòng phụ thu riêng trong folio");

        var loai = await LayAsync<HotelNoSQL.Api.DTOs.RoomTypes.RoomTypeDto>($"/api/v1/room-types/{maLoai}", AuthQuanLy);
        var sua = await ThuAsync(HttpMethod.Put, $"/api/v1/room-types/{maLoai}", AuthQuanLy,
            new { tenLoai = loai.TenLoai, soNguoiTieuChuan = 3, donGia = loai.DonGia, phuThu = 250_000m });
        if (sua.Status == HttpStatusCode.OK)
        {
            var sau = await FolioAsync(r.MaPhieuNhan, phong);
            KhangBang("NP-11b", 100_000m, sau.TongHopFolio.PhuThu, "đổi cấu hình loại phòng không làm đổi phụ thu của khách đang ở");
        }
        else Mong("NP-11b sửa loại phòng", sua, HttpStatusCode.OK);
        KetThuc();
    }


    [Fact]
    public async Task LTNP12_PhieuKhachWeb_LeTanThuCocNhanPhong()
    {
        await DangNhap2Async();
        var (maLoai, p) = await TaoLoaiPhongGiaAsync("LT NP12", 500_000m, "LT211A", "LT212A");
        var web = await KhachWebAsync("0389100121");
        var khac = await KhachWebAsync("0389100122");
        var dat = await ThuAsync(HttpMethod.Post, "/api/v1/bookings", web.Auth, new { loaiDatPhong = "CA_NHAN", ngayDonDuKien = HomNay, ngayTraDuKien = HomNay.AddDays(1), phongCanDat = new[] { new { maLoai, soLuong = 1 } } });
        Mong("NP-12a khách web đặt phòng", dat, HttpStatusCode.Created);
        if (dat.Status != HttpStatusCode.Created) { KetThuc(); return; }
        var phieu = dat.Doc<BookingDto>()!;
        KhangBang("NP-12b", "WEBSITE", phieu.NguonDat, "nguồn đặt");
        KhangBang("NP-12b2", web.MaKhach, phieu.MaKhach, "đặt cho chính mình");
        var phong = phieu.PhongDaGiu[0].MaPhong;
        Mong("NP-12c chưa thu cọc: lễ tân nhận phòng", await ThuAsync(HttpMethod.Post, UrlNhan(phieu.MaPhieuDat), AuthLeTan, YeuCauNhanPhong(1, phong)), HttpStatusCode.Conflict, "CHUA_XAC_NHAN_COC");
        Mong("NP-12d khách tự xác nhận cọc", await ThuAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/confirm-deposit", web.Auth), HttpStatusCode.Forbidden);
        Mong("NP-12e lễ tân thu cọc tiền mặt", await ThuAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/confirm-deposit", AuthLeTan), HttpStatusCode.OK);
        var nhan = await ThuAsync(HttpMethod.Post, UrlNhan(phieu.MaPhieuDat), AuthLeTan, new { phongNhan = new[] { phong }, khach = new[] { new { maPhong = phong, soNguoi = 1, cccd = "079100000121" } } });
        Mong("NP-12f nhận phòng sau khi thu cọc", nhan, HttpStatusCode.Created);
        if (nhan.Status != HttpStatusCode.Created) { KetThuc(); return; }
        var pn = nhan.Doc<CheckInResultDto>()!.MaPhieuNhan;
        Mong("NP-12g khách xem folio của mình", await ThuAsync(HttpMethod.Get, $"{UrlLuot(pn, phong)}/folio", web.Auth), HttpStatusCode.OK);
        Mong("NP-12h khách khác xem folio", await ThuAsync(HttpMethod.Get, $"{UrlLuot(pn, phong)}/folio", khac.Auth), HttpStatusCode.Forbidden);
        Mong("NP-12i khách xem phiếu của mình", await ThuAsync(HttpMethod.Get, $"/api/v1/bookings/{phieu.MaPhieuDat}", web.Auth), HttpStatusCode.OK);
        Mong("NP-12j khách khác xem phiếu", await ThuAsync(HttpMethod.Get, $"/api/v1/bookings/{phieu.MaPhieuDat}", khac.Auth), HttpStatusCode.Forbidden);
        var tra = await TraPhongAsync(pn, phong);
        var hd = await HoaDonAsync(tra.MaHoaDon!);
        KhangBang("NP-12k", web.MaKhach, hd.MaKhach, "hóa đơn thuộc về khách web");
        Mong("NP-12l khách xem hóa đơn của mình", await ThuAsync(HttpMethod.Get, $"/api/v1/invoices/{hd.MaHD}", web.Auth), HttpStatusCode.OK);
        var ho = await LayAsync<GuestDetailDto>($"/api/v1/guests/{web.MaKhach}", AuthLeTan);
        KhangBang("NP-12m", "079100000121", ho.CCCD, "CCCD khai khi nhận phòng được lưu vào hồ sơ khách web");
        _ = p;
        KetThuc();
    }
}
