using System.Net;
using HotelNoSQL.Api.DTOs.Bookings;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistDeepBookingCreateTests : ManagerDeepBase
{
    public ReceptionistDeepBookingCreateTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string Url = "/api/v1/bookings";

    private static object Dat(string? maKhach, string? maLoai, int soLuong, DateOnly don, DateOnly tra, string loai = "CA_NHAN", string? km = null)
        => new { loaiDatPhong = loai, maKhach, ngayDonDuKien = don, ngayTraDuKien = tra, phongCanDat = new[] { new { maLoai, soLuong } }, maKhuyenMai = km };

    private Task<KetQua> TaoAsync(object body, System.Net.Http.Headers.AuthenticationHeaderValue? auth = null) => ThuAsync(HttpMethod.Post, Url, auth ?? AuthLeTan, body);



    [Fact]
    public async Task LTDP02_DuLieuVaoSai_BaoDungLoi()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("TL DP2", 500_000m, "TL311", "TL312");
        var khach = await TaoKhachAsync(AuthLeTan, "0388400011");
        var don = HomNay.AddDays(9);
        var tra = HomNay.AddDays(10);

        Mong("DP-02a loại đặt phòng sai", await TaoAsync(Dat(khach, maLoai, 1, don, tra, "XYZ")), HttpStatusCode.BadRequest, "LOAI_DAT_PHONG_KHONG_HOP_LE");
        Mong("DP-02b loại đặt phòng là số", await TaoAsync(Dat(khach, maLoai, 1, don, tra, "1")), HttpStatusCode.BadRequest, "LOAI_DAT_PHONG_KHONG_HOP_LE");
        Mong("DP-02c ngày đón quá khứ", await TaoAsync(Dat(khach, maLoai, 1, HomNay.AddDays(-1), tra)), HttpStatusCode.BadRequest, "NGAY_DON_KHONG_HOP_LE");
        Mong("DP-02d trả = đón", await TaoAsync(Dat(khach, maLoai, 1, don, don)), HttpStatusCode.BadRequest, "KHOANG_NGAY_KHONG_HOP_LE");
        Mong("DP-02e trả trước đón", await TaoAsync(Dat(khach, maLoai, 1, don, don.AddDays(-1))), HttpStatusCode.BadRequest, "KHOANG_NGAY_KHONG_HOP_LE");
        Mong("DP-02f quá 90 đêm", await TaoAsync(Dat(khach, maLoai, 1, don, don.AddDays(91))), HttpStatusCode.BadRequest, "SO_DEM_QUA_DAI");
        Mong("DP-02g thiếu khách", await TaoAsync(Dat(null, maLoai, 1, don, tra)), HttpStatusCode.BadRequest, "THIEU_MA_KHACH");
        Mong("DP-02h khách khoảng trắng", await TaoAsync(Dat("   ", maLoai, 1, don, tra)), HttpStatusCode.BadRequest, "THIEU_MA_KHACH");
        Mong("DP-02i khách không tồn tại", await TaoAsync(Dat("KH-KHONG-CO", maLoai, 1, don, tra)), HttpStatusCode.NotFound, "KHONG_TIM_THAY_KHACH_HANG");
        Mong("DP-02j loại phòng không tồn tại", await TaoAsync(Dat(khach, "LP-KHONG-CO", 1, don, tra)), HttpStatusCode.NotFound, "KHONG_TIM_THAY_LOAI_PHONG");
        Mong("DP-02k thiếu mã loại", await TaoAsync(Dat(khach, null, 1, don, tra)), HttpStatusCode.BadRequest);
        Mong("DP-02l mã loại khoảng trắng", await TaoAsync(Dat(khach, "  ", 1, don, tra)), HttpStatusCode.BadRequest, "THIEU_MA_LOAI");
        Mong("DP-02m số lượng 0", await TaoAsync(Dat(khach, maLoai, 0, don, tra)), HttpStatusCode.BadRequest, "SO_LUONG_KHONG_HOP_LE");
        Mong("DP-02n số lượng âm", await TaoAsync(Dat(khach, maLoai, -3, don, tra)), HttpStatusCode.BadRequest, "SO_LUONG_KHONG_HOP_LE");
        Mong("DP-02o số lượng quá lớn (int.Max)", await TaoAsync(Dat(khach, maLoai, int.MaxValue, don, tra)), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        MongLoi4xx("DP-02p số lượng tràn int", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, raw: $"{{\"loaiDatPhong\":\"CA_NHAN\",\"maKhach\":\"{khach}\",\"ngayDonDuKien\":\"{don:yyyy-MM-dd}\",\"ngayTraDuKien\":\"{tra:yyyy-MM-dd}\",\"phongCanDat\":[{{\"maLoai\":\"{maLoai}\",\"soLuong\":99999999999}}]}}"));
        Mong("DP-02q danh sách phòng rỗng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, new { loaiDatPhong = "CA_NHAN", maKhach = khach, ngayDonDuKien = don, ngayTraDuKien = tra, phongCanDat = Array.Empty<object>() }), HttpStatusCode.BadRequest, "THIEU_PHONG_CAN_DAT");
        MongLoi4xx("DP-02r thiếu danh sách phòng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, new { loaiDatPhong = "CA_NHAN", maKhach = khach, ngayDonDuKien = don, ngayTraDuKien = tra }));
        MongLoi4xx("DP-02s ngày sai định dạng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, raw: $"{{\"loaiDatPhong\":\"CA_NHAN\",\"maKhach\":\"{khach}\",\"ngayDonDuKien\":\"2026-13-45\",\"ngayTraDuKien\":\"2026-13-46\",\"phongCanDat\":[{{\"maLoai\":\"{maLoai}\",\"soLuong\":1}}]}}"));
        MongLoi4xx("DP-02t body rỗng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, raw: ""));
        MongLoi4xx("DP-02u thiếu ngày đón (mặc định 0001-01-01)", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, raw: $"{{\"loaiDatPhong\":\"CA_NHAN\",\"maKhach\":\"{khach}\",\"phongCanDat\":[{{\"maLoai\":\"{maLoai}\",\"soLuong\":1}}]}}"));
        Mong("DP-02v đặt 1 phòng kiểu ĐOÀN", await TaoAsync(Dat(khach, maLoai, 1, don, tra, "DOAN")), HttpStatusCode.BadRequest, "DOAN_CAN_TU_2_PHONG");
        Mong("DP-02w khuyến mãi không tồn tại", await TaoAsync(Dat(khach, maLoai, 1, don, tra, km: "KM-KHONG-CO")), HttpStatusCode.NotFound, "KHONG_TIM_THAY_KHUYEN_MAI");

        var thuong = await TaoAsync(Dat(khach, maLoai, 1, HomNay, HomNay.AddDays(1), "ca_nhan"));
        Mong("DP-02x loại viết thường", thuong, HttpStatusCode.Created);
        var chin = await TaoAsync(Dat(khach, maLoai, 1, HomNay.AddDays(100), HomNay.AddDays(190)));
        Mong("DP-02y đúng 90 đêm", chin, HttpStatusCode.Created);

        var cuaKhach = await TimPhieuAsync("q=0388400011");
        KhangBang("DP-02z", 2, cuaKhach.Count, "số phiếu của khách sau chuỗi lỗi (chỉ 2 lần thành công)");
        KetThuc();
    }


    [Fact]
    public async Task LTDP03_PhongTrongGiaVaCoc()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("TL DP3", 500_000m, "TL321", "TL322", "TL323");
        var k1 = await TaoKhachAsync(AuthLeTan, "0388400021");
        var k2 = await TaoKhachAsync(AuthLeTan, "0388400022");
        var d = HomNay.AddDays(20);

        var p1 = await TaoAsync(Dat(k1, maLoai, 1, d, d.AddDays(3)));
        Mong("DP-03a đặt 3 đêm", p1, HttpStatusCode.Created);
        if (p1.Status == HttpStatusCode.Created)
        {
            var b = p1.Doc<BookingDto>()!;
            await XacNhanCocAsync(AuthLeTan, b.MaPhieuDat);
            var tongPhong = b.PhongDaGiu.Sum(x => x.ThanhTien);
            KhangBang("DP-03b", tongPhong, b.TongTienDuKien, "tổng tiền dự kiến = tổng các phòng giữ");
            Khang("DP-03b", b.TongTienDuKien >= 3 * 500_000m * 0.99m, $"3 đêm × 500.000 phải ≥ ~1.500.000, thực tế {b.TongTienDuKien}");
            KhangBang("DP-03c", Math.Round(b.TongTienDuKien * 0.5m, 0, MidpointRounding.AwayFromZero), b.TienCoc, "cọc = 50% tổng tiền");
            Khang("DP-03d", b.PhongDaGiu.Count == 1 && phongs.Contains(b.PhongDaGiu[0].MaPhong), "giữ đúng 1 phòng thuộc loại đã chọn");
        }

        var p2 = await TaoAsync(Dat(k2, maLoai, 2, d, d.AddDays(1), "DOAN"));
        Mong("DP-03e đặt đoàn 2 phòng", p2, HttpStatusCode.Created);
        if (p2.Status == HttpStatusCode.Created) await XacNhanCocAsync(AuthLeTan, p2.Doc<BookingDto>()!.MaPhieuDat);
        Mong("DP-03f hết phòng", await TaoAsync(Dat(k2, maLoai, 1, d, d.AddDays(1))), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        Mong("DP-03g khoảng ngày bao trùm lúc cả 3 phòng đều bận", await TaoAsync(Dat(k2, maLoai, 1, d, d.AddDays(4))), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        Mong("DP-03h đón đúng ngày phiếu khác trả (p2 trả ngày d+1, p1 trả d+3)", await TaoAsync(Dat(k2, maLoai, 2, d.AddDays(1), d.AddDays(2), "DOAN")), HttpStatusCode.Created);
        Mong("DP-03i trước khoảng đã đặt", await TaoAsync(Dat(k2, maLoai, 3, d.AddDays(-5), d.AddDays(-4), "DOAN")), HttpStatusCode.Created);

        var (loaiBt, phongBt) = await TaoLoaiPhongGiaAsync("TL DP3B", 500_000m, "TL331", "TL332");
        await ThuAsync(HttpMethod.Patch, $"/api/v1/rooms/{phongBt[0]}/status", AuthQuanLy, new { tinhTrang = "OOO", ghiChu = "Bảo trì DP-03" });
        Mong("DP-03j đặt 2 phòng khi 1 phòng bảo trì", await TaoAsync(Dat(k1, loaiBt, 2, d, d.AddDays(1), "DOAN")), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        var mot = await TaoAsync(Dat(k1, loaiBt, 1, d, d.AddDays(1)));
        Mong("DP-03k đặt 1 phòng khi 1 phòng bảo trì", mot, HttpStatusCode.Created);
        if (mot.Status == HttpStatusCode.Created)
            KhangBang("DP-03k", phongBt[1], mot.Doc<BookingDto>()!.PhongDaGiu[0].MaPhong, "phải giữ phòng không bảo trì");

        var huy = await ThuAsync(HttpMethod.Post, $"{Url}/{(mot.Doc<BookingDto>()?.MaPhieuDat)}/cancel", AuthLeTan, new { });
        Mong("DP-03l hủy phiếu", huy, HttpStatusCode.OK);
        Mong("DP-03m đặt lại phòng vừa trả", await TaoAsync(Dat(k2, loaiBt, 1, d, d.AddDays(1))), HttpStatusCode.Created);

        var (loaiO, phongO) = await TaoLoaiPhongGiaAsync("TL DP3C", 500_000m, "TL341");
        var luot = await NhanPhongWalkInAsync(AuthLeTan, k1, phongO[0], 1);
        Mong("DP-03n đặt trùng thời gian phòng đang có khách", await TaoAsync(Dat(k2, loaiO, 1, HomNay, HomNay.AddDays(1))), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        Mong("DP-03o đặt sau ngày khách trả dự kiến", await TaoAsync(Dat(k2, loaiO, 1, HomNay.AddDays(1), HomNay.AddDays(2))), HttpStatusCode.Created);
        Khang("DP-03p", luot.MaPhieuNhan.Length > 0, "dựng lượt ở");
        KetThuc();
    }


    [Fact]
    public async Task LTDP04_DatDongThoi_KhongGiuTrungPhong()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("TL DP4", 500_000m, "TL351", "TL352");
        var khach = new List<string>();
        for (var i = 0; i < 6; i++) khach.Add(await TaoKhachAsync(AuthLeTan, $"038840003{i}"));
        var d = HomNay.AddDays(30);

        var kq = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Post, Url, AuthLeTan, Dat(khach[i], maLoai, 1, d, d.AddDays(2))));
        KhangBang("DP-04a", 6, kq.Count(x => x.Status == HttpStatusCode.Created), "phiếu chờ cọc đều tạo được");
        var maPhieus = kq.Where(x => x.Status == HttpStatusCode.Created).Select(x => System.Text.Json.JsonDocument.Parse(x.Body).RootElement.GetProperty("data").GetProperty("maPhieuDat").GetString()!).ToList();
        var coc = await ChayDongThoiAsync(maPhieus.Count, i => GuiAsync(HttpMethod.Post, $"{Url}/{maPhieus[i]}/confirm-deposit", AuthLeTan));
        KhangBang("DP-04a2", 2, coc.Count(x => x.Status == HttpStatusCode.OK), "chỉ 2 phòng nên chỉ 2 phiếu giữ được phòng");
        Khang("DP-04a3", coc.Where(x => x.Status != HttpStatusCode.OK).All(x => x.Status == HttpStatusCode.Conflict), $"các lần còn lại phải 409:{Environment.NewLine}{MoTa(coc)}");

        var phieus = await TimPhieuAsync($"tuNgay={d:yyyy-MM-dd}&denNgay={d:yyyy-MM-dd}&q=Khách Khối 8 03884000");
        var phongGiu = new List<string>();
        foreach (var p in phieus.Where(x => x.TrangThai == "DA_XAC_NHAN"))
            phongGiu.AddRange((await LayAsync<BookingDto>($"{Url}/{p.MaPhieuDat}", AuthLeTan)).PhongDaGiu.Select(x => x.MaPhong));
        KhangBang("DP-04b", phongGiu.Count, phongGiu.Distinct().Count(), "không phòng nào bị giữ cho hai phiếu cùng ngày");

        var (maLoai2, _) = await TaoLoaiPhongGiaAsync("TL DP4B", 500_000m, "TL361", "TL362", "TL363");
        var kq2 = await ChayDongThoiAsync(4, _ => GuiAsync(HttpMethod.Post, Url, AuthLeTan, Dat(khach[0], maLoai2, 1, d, d.AddDays(1))));
        var ma2 = kq2.Where(x => x.Status == HttpStatusCode.Created).Select(x => System.Text.Json.JsonDocument.Parse(x.Body).RootElement.GetProperty("data").GetProperty("maPhieuDat").GetString()!).ToList();
        var coc2 = await ChayDongThoiAsync(ma2.Count, i => GuiAsync(HttpMethod.Post, $"{Url}/{ma2[i]}/confirm-deposit", AuthLeTan));
        Khang("DP-04c", coc2.Count(x => x.Status == HttpStatusCode.OK) <= 3, "đặt trùng lặp không được vượt số phòng của loại");
        KetThuc();
    }


    [Fact]
    public async Task LTDP05_XacNhanCocSauKhiTao()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("TL DP5", 500_000m, "TL371", "TL372", "TL373");
        var khach = await TaoKhachAsync(AuthLeTan, "0388400041");
        var authWeb = await DangNhapAsync(await TaoKhachDangNhapAsync("0388400042"), "KhachDeep@2026");
        var tao = async (int n) => (await TaoPhieuDatAsync(AuthLeTan, khach, maLoai, 1, HomNay.AddDays(n), HomNay.AddDays(n + 1))).MaPhieuDat;
        var p = await tao(15);

        Mong("DP-05a chưa đăng nhập", await ThuAsync(HttpMethod.Post, $"{Url}/{p}/confirm-deposit", null), HttpStatusCode.Unauthorized);
        Mong("DP-05b quản lý xác nhận", await ThuAsync(HttpMethod.Post, $"{Url}/{p}/confirm-deposit", AuthQuanLy), HttpStatusCode.Forbidden);
        Mong("DP-05d khách web tự xác nhận cọc", await ThuAsync(HttpMethod.Post, $"{Url}/{p}/confirm-deposit", authWeb), HttpStatusCode.Forbidden);
        Mong("DP-05e phiếu không tồn tại", await ThuAsync(HttpMethod.Post, $"{Url}/BK00000000-9999/confirm-deposit", AuthLeTan), HttpStatusCode.NotFound, "KHONG_TIM_THAY_DAT_PHONG");

        var authLeTan2 = await DangNhapAsync("letan2");
        var kq = await ChayDongThoiAsync(5, i => GuiAsync(HttpMethod.Post, $"{Url}/{p}/confirm-deposit", i % 2 == 0 ? AuthLeTan : authLeTan2));
        KhangBang("DP-05f", 1, kq.Count(x => x.Status == HttpStatusCode.OK), "số lần xác nhận cọc thành công khi bấm đồng thời");
        Khang("DP-05f", kq.Where(x => x.Status != HttpStatusCode.OK).All(x => x.Status == HttpStatusCode.Conflict), $"các lần còn lại phải 409:{Environment.NewLine}{MoTa(kq)}");
        var xong = await LayAsync<BookingDto>($"{Url}/{p}", AuthLeTan);
        KhangBang("DP-05g", "DA_XAC_NHAN", xong.TrangThai, "trạng thái sau xác nhận");
        var nk = (await NhatKyAsync($"q={p}")).Count(x => x.HanhDong == "XAC_NHAN_COC");
        KhangBang("DP-05h", 1, nk, "số dòng nhật ký XAC_NHAN_COC");
        Mong("DP-05i xác nhận lại", await ThuAsync(HttpMethod.Post, $"{Url}/{p}/confirm-deposit", AuthLeTan), HttpStatusCode.Conflict, "TRANG_THAI_KHONG_HOP_LE");

        var huy = await tao(16);
        await ThuAsync(HttpMethod.Post, $"{Url}/{huy}/cancel", AuthLeTan, new { });
        Mong("DP-05j xác nhận cọc phiếu đã hủy", await ThuAsync(HttpMethod.Post, $"{Url}/{huy}/confirm-deposit", AuthLeTan), HttpStatusCode.Conflict, "TRANG_THAI_KHONG_HOP_LE");

        var qua = await tao(2);
        await LuiNgayPhieuAsync(qua, 5);
        var cocQuaHan = await ThuAsync(HttpMethod.Post, $"{Url}/{qua}/confirm-deposit", AuthLeTan);
        Khang("DP-05k", cocQuaHan.Status != HttpStatusCode.OK, "xác nhận cọc cho phiếu ĐÃ QUÁ NGÀY ĐÓN (khách không đến) vẫn thành công, giữ phòng đã quá hạn");
        KetThuc();
    }



    [Fact]
    public async Task LTDP07_KhuyenMai_DieuKienLuotDungVaTraLuot()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("TL DP7", 500_000m, "TL381", "TL382", "TL383", "TL384", "TL385", "TL386");
        var khach = await TaoKhachAsync(AuthLeTan, "0388400071");
        var kmReq = new { tenKM = "TL KM Test DP7", phanTramKM = 10, giaTri = 10, loaiKM = "PHAN_TRAM", ngayBatDau = HomNay.AddDays(-1), ngayKetThuc = HomNay.AddDays(80), soLuongGioiHan = 2, soDemToiThieu = 2, dieuKien = "Từ 2 đêm" };
        var tao = await ThuAsync(HttpMethod.Post, "/api/v1/promotions", AuthQuanLy, kmReq);
        Mong("DP-07 dựng khuyến mãi", tao, HttpStatusCode.Created);
        if (tao.Status != HttpStatusCode.Created) { KetThuc(); return; }
        var maKM = tao.Data().GetProperty("maKM").GetString()!;
        var d = HomNay.AddDays(35);

        Mong("DP-07a chưa đủ số đêm tối thiểu", await TaoAsync(Dat(khach, maLoai, 1, d, d.AddDays(1), km: maKM)), HttpStatusCode.Conflict, "KHUYEN_MAI_KHONG_DU_DIEU_KIEN");
        KhangBang("DP-07b", 0, (await ThuAsync(HttpMethod.Get, $"/api/v1/promotions/{maKM}", AuthQuanLy)).Data().GetProperty("soLuongDaSuDung").GetInt32(), "lượt dùng sau lần bị từ chối (không tính)");

        var p1 = await TaoAsync(Dat(khach, maLoai, 1, d, d.AddDays(2), km: maKM));
        Mong("DP-07c đặt 2 đêm có khuyến mãi", p1, HttpStatusCode.Created);
        string? ma1 = null;
        if (p1.Status == HttpStatusCode.Created)
        {
            var b = p1.Doc<BookingDto>()!;
            ma1 = b.MaPhieuDat;
            var tongPhong = b.PhongDaGiu.Sum(x => x.ThanhTien);
            KhangBang("DP-07d", Math.Round(tongPhong * 0.1m, 0), b.TongKhuyenMai, "10% tổng tiền phòng");
        }
        var p2 = await TaoAsync(Dat(khach, maLoai, 1, d.AddDays(5), d.AddDays(7), km: maKM));
        Mong("DP-07e đặt lần 2", p2, HttpStatusCode.Created);
        Mong("DP-07f hết lượt (giới hạn 2)", await TaoAsync(Dat(khach, maLoai, 1, d.AddDays(10), d.AddDays(12), km: maKM)), HttpStatusCode.Conflict, "KHUYEN_MAI_HET_LUOT");
        KhangBang("DP-07g", 2, (await ThuAsync(HttpMethod.Get, $"/api/v1/promotions/{maKM}", AuthQuanLy)).Data().GetProperty("soLuongDaSuDung").GetInt32(), "lượt dùng sau 2 phiếu");

        if (ma1 is not null) Mong("DP-07h hủy phiếu có khuyến mãi", await ThuAsync(HttpMethod.Post, $"{Url}/{ma1}/cancel", AuthLeTan, new { }), HttpStatusCode.OK);
        KhangBang("DP-07i", 1, (await ThuAsync(HttpMethod.Get, $"/api/v1/promotions/{maKM}", AuthQuanLy)).Data().GetProperty("soLuongDaSuDung").GetInt32(), "lượt dùng sau khi hủy 1 phiếu");
        if (p2.Status == HttpStatusCode.Created)
        {
            var ma2 = p2.Doc<BookingDto>()!.MaPhieuDat;
            await LuiNgayPhieuAsync(ma2, 45);
            Mong("DP-07j không đến", await ThuAsync(HttpMethod.Post, $"{Url}/{ma2}/no-show", AuthLeTan, new { }), HttpStatusCode.OK);
            KhangBang("DP-07k", 0, (await ThuAsync(HttpMethod.Get, $"/api/v1/promotions/{maKM}", AuthQuanLy)).Data().GetProperty("soLuongDaSuDung").GetInt32(), "lượt dùng sau khi không đến");
        }

        await ThuAsync(HttpMethod.Post, $"/api/v1/promotions/{maKM}/pause", AuthQuanLy, new { lyDo = "Thử nghiệm DP-07" });
        Mong("DP-07l khuyến mãi tạm ngưng", await TaoAsync(Dat(khach, maLoai, 1, d, d.AddDays(2), km: maKM)), HttpStatusCode.Conflict, "KHUYEN_MAI_TAM_NGUNG");
        await ThuAsync(HttpMethod.Post, $"/api/v1/promotions/{maKM}/resume", AuthQuanLy);
        await SuaCsdlAsync(async db => await db.KhuyenMais.Where(x => x.MaKM == maKM).ExecuteUpdateAsync(s => s.SetProperty(x => x.NgayKetThuc, HomNay.AddDays(-1))));
        Mong("DP-07m khuyến mãi hết hạn", await TaoAsync(Dat(khach, maLoai, 1, d, d.AddDays(2), km: maKM)), HttpStatusCode.Conflict, "KHUYEN_MAI_HET_HAN");
        var tao2 = await ThuAsync(HttpMethod.Post, "/api/v1/promotions", AuthQuanLy, new { tenKM = "TL KM Test DP7B", phanTramKM = 10, giaTri = 10, loaiKM = "PHAN_TRAM", ngayBatDau = HomNay.AddDays(-1), ngayKetThuc = HomNay.AddDays(80), soLuongGioiHan = 1 });
        if (tao2.Status == HttpStatusCode.Created)
        {
            var km2 = tao2.Data().GetProperty("maKM").GetString()!;
            var kq = await ChayDongThoiAsync(5, i => GuiAsync(HttpMethod.Post, Url, AuthLeTan, Dat(khach, maLoai, 1, d.AddDays(20 + i * 3), d.AddDays(22 + i * 3), km: km2)));
            KhangBang("DP-07n", 1, kq.Count(x => x.Status == HttpStatusCode.Created), "khuyến mãi giới hạn 1 lượt, 5 yêu cầu cùng lúc");
            KhangBang("DP-07o", 1, (await ThuAsync(HttpMethod.Get, $"/api/v1/promotions/{km2}", AuthQuanLy)).Data().GetProperty("soLuongDaSuDung").GetInt32(), "lượt dùng ghi nhận");
        }
        else Loi.Add($"[DP-07n] không dựng được khuyến mãi 2: {(int)tao2.Status} {Cat(tao2.Raw)}");
        KetThuc();
    }

}
