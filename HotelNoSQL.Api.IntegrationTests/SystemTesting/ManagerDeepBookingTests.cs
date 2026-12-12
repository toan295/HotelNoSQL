using System.Diagnostics;
using System.Net;
using HotelNoSQL.Api.DTOs.Bookings;
using HotelNoSQL.Api.DTOs.Stays;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerDeepBookingTests : ManagerDeepBase
{
    public ManagerDeepBookingTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string Url = "/api/v1/bookings";

    private static object DatPhong(string maKhach, string maLoai, int soLuong, DateOnly don, DateOnly tra, string loai = "CA_NHAN")
        => new { loaiDatPhong = loai, maKhach, ngayDonDuKien = don, ngayTraDuKien = tra, phongCanDat = new[] { new { maLoai, soLuong } } };

    private async Task<(string MaLoai, List<string> Phong)> LoaiAsync(string ten, params string[] phongs) => await TaoLoaiPhongGiaAsync(ten, 500_000m, phongs);

    private async Task<BookingDto> PhieuAsync(string maKhach, string maLoai, int don, int tra, int soPhong = 1, bool coc = false)
    {
        var p = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, soPhong, HomNay.AddDays(don), HomNay.AddDays(tra));
        return coc ? await XacNhanCocAsync(AuthLeTan, p.MaPhieuDat) : p;
    }

    private Task<KetQua> Huy(string ma, object? body = null, System.Net.Http.Headers.AuthenticationHeaderValue? auth = null)
        => ThuAsync(HttpMethod.Post, $"{Url}/{ma}/cancel", auth ?? AuthQuanLy, body ?? new { });

    private async Task<BookingDto> LayPhieuAsync(string ma) => await LayAsync<BookingDto>($"{Url}/{ma}", AuthQuanLy);



    [Fact]
    public async Task DP02_TaoPhieu_NhapSai_BaoDungLoi_KhongGiuPhong()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await LoaiAsync("DEEP DP2", "D9813", "D9814");
        var khach = await TaoKhachAsync(AuthLeTan, "0397500003");
        var d = HomNay.AddDays(40);
        var truoc = (await ThuAsync(HttpMethod.Get, $"{Url}?pageSize=1", AuthQuanLy)).Json().GetProperty("meta").GetProperty("totalItems").GetInt32();

        Mong("DP-02a ngày đón quá khứ", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, 1, HomNay.AddDays(-1), HomNay.AddDays(1))), HttpStatusCode.BadRequest, "NGAY_DON_KHONG_HOP_LE");
        Mong("DP-02b trả = đón", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, 1, d, d)), HttpStatusCode.BadRequest, "KHOANG_NGAY_KHONG_HOP_LE");
        Mong("DP-02c trả < đón", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, 1, d, d.AddDays(-1))), HttpStatusCode.BadRequest, "KHOANG_NGAY_KHONG_HOP_LE");
        Mong("DP-02d không có phòng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, new { loaiDatPhong = "CA_NHAN", maKhach = khach, ngayDonDuKien = d, ngayTraDuKien = d.AddDays(1), phongCanDat = Array.Empty<object>() }), HttpStatusCode.BadRequest, "THIEU_PHONG_CAN_DAT");
        Mong("DP-02e số lượng 0", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, 0, d, d.AddDays(1))), HttpStatusCode.BadRequest, "SO_LUONG_KHONG_HOP_LE");
        Mong("DP-02f số lượng âm", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, -3, d, d.AddDays(1))), HttpStatusCode.BadRequest, "SO_LUONG_KHONG_HOP_LE");
        Mong("DP-02g số lượng quá nhiều", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, 3, d, d.AddDays(1))), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        Mong("DP-02h số lượng int.Max", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, int.MaxValue, d, d.AddDays(1))), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        MongLoi4xx("DP-02i hai dòng cùng loại, tổng tràn int", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, new { loaiDatPhong = "DOAN", maKhach = khach, ngayDonDuKien = d, ngayTraDuKien = d.AddDays(1), phongCanDat = new[] { new { maLoai, soLuong = int.MaxValue }, new { maLoai, soLuong = int.MaxValue } } }));
        Mong("DP-02j loại phòng không tồn tại", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, "LP-KHONG-CO", 1, d, d.AddDays(1))), HttpStatusCode.NotFound, "KHONG_TIM_THAY_LOAI_PHONG");
        Mong("DP-02k thiếu mã loại", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, "  ", 1, d, d.AddDays(1))), HttpStatusCode.BadRequest, "THIEU_MA_LOAI");
        Mong("DP-02l khách không tồn tại", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong("KH-KHONG-CO", maLoai, 1, d, d.AddDays(1))), HttpStatusCode.NotFound, "KHONG_TIM_THAY_KHACH_HANG");
        Mong("DP-02m thiếu khách", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong("", maLoai, 1, d, d.AddDays(1))), HttpStatusCode.BadRequest, "THIEU_MA_KHACH");
        Mong("DP-02n loại đặt phòng sai", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, 1, d, d.AddDays(1), "KHAC")), HttpStatusCode.BadRequest, "LOAI_DAT_PHONG_KHONG_HOP_LE");
        MongLoi4xx("DP-02o không có body", await ThuAsync(HttpMethod.Post, Url, AuthLeTan));
        MongLoi4xx("DP-02p ngày sai định dạng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, raw: $$"""{"loaiDatPhong":"CA_NHAN","maKhach":"{{khach}}","ngayDonDuKien":"31/12/2026","ngayTraDuKien":"2027-01-02","phongCanDat":[{"maLoai":"{{maLoai}}","soLuong":1}]}"""));
        MongLoi4xx("DP-02q ngày không tồn tại 2026-02-30", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, raw: $$"""{"loaiDatPhong":"CA_NHAN","maKhach":"{{khach}}","ngayDonDuKien":"2026-02-30","ngayTraDuKien":"2026-03-02","phongCanDat":[{"maLoai":"{{maLoai}}","soLuong":1}]}"""));
        Mong("DP-02r Quản lý tạo phiếu", await ThuAsync(HttpMethod.Post, Url, AuthQuanLy, DatPhong(khach, maLoai, 1, d, d.AddDays(1))), HttpStatusCode.Forbidden);
        Mong("DP-02t chưa đăng nhập", await ThuAsync(HttpMethod.Post, Url, null, DatPhong(khach, maLoai, 1, d, d.AddDays(1))), HttpStatusCode.Unauthorized);

        var dong = Stopwatch.StartNew();
        var dai = await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, 1, HomNay, HomNay.AddDays(20_000)));
        dong.Stop();
        Khang("DP-02u", dai.Status is HttpStatusCode.BadRequest or HttpStatusCode.Conflict, $"[LỖ HỔNG] đặt phòng 20.000 đêm (~55 năm) phải bị từ chối, nhận {(int)dai.Status} sau {dong.ElapsedMilliseconds}ms: {Cat(dai.Raw, 200)}");
        if (dai.Status == HttpStatusCode.Created) await Huy(dai.Doc<BookingDto>()!.MaPhieuDat, new { lyDo = "dọn dẹp test" });

        var sau = (await ThuAsync(HttpMethod.Get, $"{Url}?pageSize=1", AuthQuanLy)).Json().GetProperty("meta").GetProperty("totalItems").GetInt32();
        KhangBang("DP-02v lỗi nhập liệu không tạo phiếu", truoc + (dai.Status == HttpStatusCode.Created ? 1 : 0), sau, "tổng số phiếu");
        var p1 = Mong("DP-02w tạo 2 phòng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, 2, d, d.AddDays(2), "DOAN")), HttpStatusCode.Created).Doc<BookingDto>()!;
        KhangBang("DP-02x số phòng giữ", 2, p1.PhongDaGiu.Count);
        KhangBang("DP-02y cọc = 50%", Math.Round(p1.TongTienDuKien * 0.5m), p1.TienCoc);
        KhangBang("DP-02z trạng thái", "CHO_XAC_NHAN", p1.TrangThai);
        await XacNhanCocAsync(AuthLeTan, p1.MaPhieuDat);
        Mong("DP-02za hết phòng trong khoảng chồng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, 1, d.AddDays(1), d.AddDays(3))), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        Mong("DP-02zb ngày liền kề (đón = ngày trả của phiếu kia) vẫn đặt được", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, 2, d.AddDays(2), d.AddDays(3))), HttpStatusCode.Created);
        KhangBang("DP-02zc nguồn đặt", "QUAY_LE_TAN", p1.NguonDat);
        _ = phongs;
        KetThuc();
    }

    [Fact]
    public async Task DP02b_PhongBaoTri_KhongDuocGiu_VaDongThoiPhongCuoiCung()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await LoaiAsync("DEEP DP3", "D9815", "D9816");
        var khach = await TaoKhachAsync(AuthLeTan, "0397500004");
        Mong("DP-02b1 khóa phòng 1", await ThuAsync(HttpMethod.Patch, $"/api/v1/rooms/{phongs[0]}/status", AuthQuanLy, new { tinhTrang = "OOO", ghiChu = "Thử" }), HttpStatusCode.OK);
        Mong("DP-02b2 đặt 2 phòng khi 1 phòng bảo trì", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, 2, HomNay.AddDays(50), HomNay.AddDays(51))), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        var ok = Mong("DP-02b3 đặt 1 phòng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai, 1, HomNay.AddDays(50), HomNay.AddDays(51))), HttpStatusCode.Created).Doc<BookingDto>()!;
        KhangBang("DP-02b4 không giữ phòng bảo trì", phongs[1], ok.PhongDaGiu[0].MaPhong);

        var (maLoai2, _) = await LoaiAsync("DEEP DP3b", "D9817");
        var kq = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Post, Url, AuthLeTan, DatPhong(khach, maLoai2, 1, HomNay.AddDays(60), HomNay.AddDays(61))));
        KhangBang("DP-12a cả 6 phiếu chờ cọc đều tạo được", 6, kq.Count(x => x.Status == HttpStatusCode.Created), MoTa(kq));
        var maPhieus = kq.Where(x => x.Status == HttpStatusCode.Created).Select(x => System.Text.Json.JsonDocument.Parse(x.Body).RootElement.GetProperty("data").GetProperty("maPhieuDat").GetString()!).ToList();
        var coc = await ChayDongThoiAsync(maPhieus.Count, i => GuiAsync(HttpMethod.Post, $"{Url}/{maPhieus[i]}/confirm-deposit", AuthLeTan));
        KhangBang("DP-12b đúng 1 phiếu giữ được phòng", 1, coc.Count(x => x.Status == HttpStatusCode.OK), MoTa(coc));
        Khang("DP-12c", coc.All(x => x.Status is HttpStatusCode.OK or HttpStatusCode.Conflict), $"phần còn lại phải 409, không 500: {MoTa(coc)}");
        var dem = await DocCsdlAsync(db => db.PhieuDatPhongs.CountAsync(x => x.NgayDonDuKien == HomNay.AddDays(60) && x.TrangThai == HotelNoSQL.Domain.Enums.TrangThaiPhieuDat.DA_XAC_NHAN && x.ChiTietPhieuDats.Any(c => c.Phong.MaLoai == maLoai2)));
        KhangBang("DP-12d chỉ 1 phiếu đã cọc trong CSDL", 1, dem);
        KetThuc();
    }


    [Fact]
    public async Task DP04_SuaPhieu_DungThiTinhLaiGiaCoc_XemTruocKhongLuu_NhatKy()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await LoaiAsync("DEEP DP5", "D9822", "D9823", "D9824");
        var khach = await TaoKhachAsync(AuthLeTan, "0397500006");
        var da = await PhieuAsync(khach, maLoai, 10, 12, coc: true);
        var chua = await PhieuAsync(khach, maLoai, 10, 12);
        KhangBang("DP-04a cọc ban đầu", 500_000m, chua.TienCoc);
        var lyDo = "Khách gia hạn thêm 1 đêm";
        var moiTra = HomNay.AddDays(13);

        var xem = await ThuAsync(HttpMethod.Post, $"{Url}/{chua.MaPhieuDat}/preview-update", AuthQuanLy, new { ngayTraDuKien = moiTra });
        Mong("DP-04b xem trước không cần lý do", xem, HttpStatusCode.OK);
        if (xem.Status == HttpStatusCode.OK)
        {
            var x = xem.Doc<BookingChangePreviewDto>()!;
            Khang("DP-04c", x.TongCu == 1_000_000m && x.TongMoi == 1_500_000m && x.ChenhLech == 500_000m && x.TienCocMoi == 750_000m && !x.DaThuCoc, $"xem trước: tổng 1.000.000→1.500.000, cọc →750.000 (thực tế {x.TongCu}→{x.TongMoi}, cọc {x.TienCocMoi})");
        }
        var sauXem = await LayPhieuAsync(chua.MaPhieuDat);
        Khang("DP-04d", sauXem.NgayTraDuKien == chua.NgayTraDuKien && sauXem.TienCoc == 500_000m, "xem trước không được lưu gì");
        Khang("DP-04e", !(await NhatKyAsync($"q={chua.MaPhieuDat}")).Any(x => x.HanhDong == "SUA_DAT_PHONG"), "xem trước không ghi nhật ký");

        var s1 = Mong("DP-04f sửa phiếu chưa thu cọc", await ThuAsync(HttpMethod.Put, $"{Url}/{chua.MaPhieuDat}", AuthQuanLy, new { ngayTraDuKien = moiTra, lyDo }), HttpStatusCode.OK).Doc<BookingDto>()!;
        KhangBang("DP-04g tổng mới", 1_500_000m, s1.TongTienDuKien);
        KhangBang("DP-04h cọc tính lại", 750_000m, s1.TienCoc);
        KhangBang("DP-04i trạng thái giữ nguyên", "CHO_XAC_NHAN", s1.TrangThai);

        var s2 = Mong("DP-04j sửa phiếu đã thu cọc", await ThuAsync(HttpMethod.Put, $"{Url}/{da.MaPhieuDat}", AuthQuanLy, new { ngayTraDuKien = moiTra, lyDo }), HttpStatusCode.OK).Doc<BookingDto>()!;
        KhangBang("DP-04k cọc đã thu giữ nguyên", 500_000m, s2.TienCoc);
        KhangBang("DP-04l tổng mới", 1_500_000m, s2.TongTienDuKien);
        KhangBang("DP-04m trạng thái giữ nguyên", "DA_XAC_NHAN", s2.TrangThai);

        var phongCu = s2.PhongDaGiu[0].MaPhong;
        var rong = phongs.Single(x => x != phongCu && x != s1.PhongDaGiu[0].MaPhong);
        var dp = Mong("DP-04n đổi phòng cùng loại", await ThuAsync(HttpMethod.Put, $"{Url}/{da.MaPhieuDat}", AuthQuanLy, new { lyDo = "Phòng cũ hỏng", doiPhong = new[] { new { maPhongCu = phongCu, maPhongMoi = rong } } }), HttpStatusCode.OK).Doc<BookingDto>()!;
        KhangBang("DP-04o phòng mới", rong, dp.PhongDaGiu.Single().MaPhong);
        KhangBang("DP-04p giá không đổi khi cùng loại", 1_500_000m, dp.TongTienDuKien);

        var nk = (await NhatKyAsync($"q={da.MaPhieuDat}")).Where(x => x.HanhDong == "SUA_DAT_PHONG").ToList();
        Khang("DP-04q", nk.Count == 2 && nk.All(x => x.TaiKhoan == "quanly"), $"2 dòng SUA_DAT_PHONG do quanly (thực tế {nk.Count})");
        Khang("DP-04r", nk.Any(x => (x.ChiTiet ?? "").Contains("tongCu=1000000") && (x.ChiTiet ?? "").Contains("tongMoi=1500000") && (x.ChiTiet ?? "").Contains("Khách gia hạn thêm 1 đêm")), "nhật ký ghi tổng trước/sau + lý do");
        var ls = await LichSuPhieuAsync(da.MaPhieuDat);
        Khang("DP-04s", ls.Count(x => x.HanhDong == "SUA_DAT_PHONG") == 2 && ls.Any(x => x.HanhDong == "XAC_NHAN_COC") && ls.Any(x => x.HanhDong == "TAO_DAT_PHONG"), "lịch sử phiếu có tạo / xác nhận cọc / 2 lần sửa");

        Mong("DP-04t lễ tân sửa", await ThuAsync(HttpMethod.Put, $"{Url}/{chua.MaPhieuDat}", AuthLeTan, new { ngayTraDuKien = HomNay.AddDays(14), lyDo = "Thêm 1 đêm nữa" }), HttpStatusCode.OK);
        KetThuc();
    }

    [Fact]
    public async Task DP05_SuaHuyKhongDen_SauKhiPhieuDaKetThuc_HoacDaNhanPhong()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await LoaiAsync("DEEP DP6", "D9825", "D9826", "D9827", "D9828");
        var khach = await TaoKhachAsync(AuthLeTan, "0397500007");
        var daHuy = await PhieuAsync(khach, maLoai, 10, 12);
        Mong("DP-05z hủy trước", await Huy(daHuy.MaPhieuDat, new { lyDo = "Khách đổi ý" }), HttpStatusCode.OK);
        var khongDen = await PhieuAsync(khach, maLoai, 0, 3, coc: true);
        await LuiNgayPhieuAsync(khongDen.MaPhieuDat, 2);
        Mong("DP-05y đánh dấu không đến", await ThuAsync(HttpMethod.Post, $"{Url}/{khongDen.MaPhieuDat}/no-show", AuthQuanLy, new { }), HttpStatusCode.OK);
        var nhan = await PhieuAsync(khach, maLoai, 0, 1, coc: true);
        var maPN = (await DocDataAsync<CheckInResultDto>(await GuiAsync(HttpMethod.Post, $"{Url}/{nhan.MaPhieuDat}/check-in", AuthLeTan, YeuCauNhanPhong(1, nhan.PhongDaGiu[0].MaPhong)), HttpStatusCode.Created)).MaPhieuNhan;

        foreach (var (kb, ma, maLoi) in new[] { ("đã hủy", daHuy.MaPhieuDat, "TRANG_THAI_KHONG_HOP_LE"), ("không đến", khongDen.MaPhieuDat, "TRANG_THAI_KHONG_HOP_LE"), ("đã nhận phòng", nhan.MaPhieuDat, "KHONG_THE_SUA_DA_NHAN_PHONG") })
        {
            Mong($"DP-05a sửa phiếu {kb}", await ThuAsync(HttpMethod.Put, $"{Url}/{ma}", AuthQuanLy, new { ngayTraDuKien = HomNay.AddDays(20), lyDo = "x" }), HttpStatusCode.Conflict, maLoi);
            Mong($"DP-05b xem trước phiếu {kb}", await ThuAsync(HttpMethod.Post, $"{Url}/{ma}/preview-update", AuthQuanLy, new { ngayTraDuKien = HomNay.AddDays(20) }), HttpStatusCode.Conflict, maLoi);
            Mong($"DP-05c hủy phiếu {kb}", await Huy(ma, new { lyDo = "x" }), HttpStatusCode.Conflict, kb == "đã nhận phòng" ? "KHONG_THE_HUY_DA_NHAN_PHONG" : "TRANG_THAI_KHONG_HOP_LE");
            Mong($"DP-05d không đến phiếu {kb}", await ThuAsync(HttpMethod.Post, $"{Url}/{ma}/no-show", AuthQuanLy, new { }), HttpStatusCode.Conflict);
            Mong($"DP-05e xác nhận cọc phiếu {kb}", await ThuAsync(HttpMethod.Post, $"{Url}/{ma}/confirm-deposit", AuthLeTan), HttpStatusCode.Conflict, "TRANG_THAI_KHONG_HOP_LE");
        }
        _ = maPN;
        var h = await LayPhieuAsync(daHuy.MaPhieuDat);
        Khang("DP-05f", h.TrangThai == "DA_HUY", "phiếu đã hủy vẫn giữ trạng thái sau các thao tác bị từ chối");
        KetThuc();
    }


    [Fact]
    public async Task DP06b_DongThoi_HuyCungMotPhieu_ChiMotLan()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await LoaiAsync("DEEP DP8", "D9836", "D9837");
        var khach = await TaoKhachAsync(AuthLeTan, "0397500010");
        var phieu = await PhieuAsync(khach, maLoai, 45, 47, coc: true);
        var kq = await ChayDongThoiAsync(6, i => i % 2 == 0
            ? GuiAsync(HttpMethod.Post, $"{Url}/{phieu.MaPhieuDat}/cancel", AuthQuanLy, new { lyDo = $"Hủy đồng thời {i}" })
            : GuiAsync(HttpMethod.Post, $"{Url}/{phieu.MaPhieuDat}/no-show", AuthQuanLy, new { }));
        KhangBang("DP-12d đúng 1 thao tác thắng", 1, kq.Count(x => x.Status == HttpStatusCode.OK), MoTa(kq));
        Khang("DP-12e", kq.All(x => x.Status is HttpStatusCode.OK or HttpStatusCode.Conflict), $"phần còn lại 409, không 500:\n{MoTa(kq)}");
        KetThuc();
    }



}
