using System.Net;
using HotelNoSQL.Api.DTOs.Bookings;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistDeepBookingInfoTests : ManagerDeepBase
{
    public ReceptionistDeepBookingInfoTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string Url = "/api/v1/bookings";

    private async Task<(string MaLoai, List<string> Phong)> LoaiAsync(string ten, params string[] phongs) => await TaoLoaiPhongGiaAsync(ten, 500_000m, phongs);

    private async Task<string> PhieuAsync(string maKhach, string maLoai, int don, int tra, bool coc = false, int soPhong = 1)
    {
        var p = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, soPhong, HomNay.AddDays(don), HomNay.AddDays(tra));
        if (coc) await XacNhanCocAsync(AuthLeTan, p.MaPhieuDat);
        return p.MaPhieuDat;
    }

    private async Task<BookingDto> LayPhieuAsync(string ma) => await LayAsync<BookingDto>($"{Url}/{ma}", AuthLeTan);

    private Task<KetQua> Huy(string ma, object? body = null) => ThuAsync(HttpMethod.Post, $"{Url}/{ma}/cancel", AuthLeTan, body ?? new { });

    private async Task<Dictionary<string, (bool ChoPhep, bool BatBuoc)>> ThaoTacAsync(string ma, System.Net.Http.Headers.AuthenticationHeaderValue? auth = null)
    {
        var kq = await ThuAsync(HttpMethod.Get, $"{Url}/{ma}/overview", auth ?? AuthLeTan);
        Assert.Equal(HttpStatusCode.OK, kq.Status);
        return kq.Data().GetProperty("thaoTac").EnumerateArray().ToDictionary(x => x.GetProperty("ma").GetString()!, x => (x.GetProperty("choPhep").GetBoolean(), x.GetProperty("batBuocLyDo").GetBoolean()));
    }


    private Task<KetQua> Hủy2(string ma, System.Net.Http.Headers.AuthenticationHeaderValue auth) => ThuAsync(HttpMethod.Post, $"{Url}/{ma}/cancel", auth, new { });


    [Fact]
    public async Task LTTT02_BangThaoTac_KhopVoiHanhViThat()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await LoaiAsync("TL TT2", "TL511", "TL512", "TL513", "TL514");
        var khach = await TaoKhachAsync(AuthLeTan, "0388500011");

        var cho = await PhieuAsync(khach, maLoai, 15, 16);
        var t1 = await ThaoTacAsync(cho);
        Khang("TT-02a", t1["XAC_NHAN_COC"].ChoPhep && t1["SUA_PHIEU"].ChoPhep && t1["HUY"].ChoPhep, "phiếu chờ cọc: lễ tân phải xác nhận cọc / sửa / hủy được");
        Khang("TT-02a", !t1["KHONG_DEN"].ChoPhep && !t1.ContainsKey("GHI_DE_CHINH_SACH") && !t1.ContainsKey("HOAN_TIEN"), "phiếu chờ cọc: chưa tới hạn không đến; không còn ghi đè chính sách / hoàn tiền");
        var ov = await ThuAsync(HttpMethod.Get, $"{Url}/{cho}/overview", AuthLeTan);
        KhangBang("TT-02b", false, ov.Data().GetProperty("daThuCoc").GetBoolean(), "daThuCoc của phiếu chờ");
        KhangBang("TT-02b", 1, ov.Data().GetProperty("soDem").GetInt32(), "số đêm");
        KhangBang("TT-02b", "QUAY_LE_TAN", ov.Data().GetProperty("nguonDat").GetString(), "nguồn đặt");
        KhangBang("TT-02b", "letan", ov.Data().GetProperty("nguoiTao").GetString()?.Split(' ', '(').FirstOrDefault(x => x == "letan") ?? ov.Data().GetProperty("nguoiTao").GetString(), "người tạo (tài khoản hoặc họ tên có tài khoản)");

        await XacNhanCocAsync(AuthLeTan, cho);
        var t2 = await ThaoTacAsync(cho);
        Khang("TT-02c", !t2["XAC_NHAN_COC"].ChoPhep, "đã cọc rồi thì không xác nhận lại");
        var ov2 = await ThuAsync(HttpMethod.Get, $"{Url}/{cho}/overview", AuthLeTan);
        KhangBang("TT-02d", true, ov2.Data().GetProperty("daThuCoc").GetBoolean(), "daThuCoc sau xác nhận");
        KhangBang("TT-02d", "TIEN_MAT", ov2.Data().GetProperty("hinhThucCoc").GetString(), "hình thức cọc");
        Khang("TT-02d", (ov2.Data().GetProperty("nguoiThuCoc").GetString() ?? "").Contains("letan") || (ov2.Data().GetProperty("nguoiThuCoc").GetString() ?? "").Length > 0, "phải ghi người thu cọc");

        var qua = await PhieuAsync(khach, maLoai, 1, 2, coc: true);
        var t3a = await ThaoTacAsync(qua);
        Khang("TT-02e", !t3a["KHONG_DEN"].ChoPhep, "chưa quá ngày đón: chưa cho đánh dấu không đến");
        Mong("TT-02f đánh dấu không đến khi chưa tới hạn", await ThuAsync(HttpMethod.Post, $"{Url}/{qua}/no-show", AuthLeTan, new { }), HttpStatusCode.Conflict, "CHUA_QUA_NGAY_DON");
        await LuiNgayPhieuAsync(qua, 4);
        var t3 = await ThaoTacAsync(qua);
        Khang("TT-02g", t3["KHONG_DEN"].ChoPhep, "quá ngày đón: được đánh dấu không đến");
        var ds = await TimPhieuAsync("quaHanChuaNhan=true");
        Khang("TT-02h", ds.Any(x => x.MaPhieuDat == qua), "bộ lọc 'quá hạn chưa nhận' phải có phiếu");
        Khang("TT-02h", ds.All(x => x.TrangThai is "DA_XAC_NHAN" or "CHO_XAC_NHAN"), "bộ lọc quá hạn chỉ gồm phiếu còn giữ phòng");

        var h = await Huy(cho);
        Mong("TT-02i hủy phiếu (cho phép)", h, HttpStatusCode.OK);
        var t4 = await ThaoTacAsync(cho);
        Khang("TT-02j", t4.Values.All(v => !v.ChoPhep), "phiếu đã hủy: không còn thao tác nào");
        Mong("TT-02k xác nhận cọc phiếu đã hủy", await ThuAsync(HttpMethod.Post, $"{Url}/{cho}/confirm-deposit", AuthLeTan), HttpStatusCode.Conflict);
        Mong("TT-02l sửa phiếu đã hủy", await ThuAsync(HttpMethod.Put, $"{Url}/{cho}", AuthLeTan, new { lyDo = "Thử", ngayTraDuKien = HomNay.AddDays(20) }), HttpStatusCode.Conflict);
        Mong("TT-02m không đến phiếu đã hủy", await ThuAsync(HttpMethod.Post, $"{Url}/{cho}/no-show", AuthLeTan, new { }), HttpStatusCode.Conflict);

        var moi = await PhieuAsync(khach, maLoai, 40, 41, coc: true);
        var tq = await ThaoTacAsync(moi, AuthQuanLy);
        Khang("TT-02n", !tq["XAC_NHAN_COC"].ChoPhep, "quản lý không xác nhận cọc");
        Khang("TT-02n", tq["HUY"].BatBuoc, "quản lý hủy bắt buộc lý do");
        KetThuc();
    }


    [Fact]
    public async Task LTTT03_HuyPhieu_ChinhSachHoanCoc()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await LoaiAsync("TL TT3", "TL521", "TL522", "TL523", "TL524", "TL525", "TL526");
        var khach = await TaoKhachAsync(AuthLeTan, "0388500021");

        var p30 = await PhieuAsync(khach, maLoai, 30, 31, coc: true);
        var p29 = await PhieuAsync(khach, maLoai, 29, 30, coc: true);
        var pChua = await PhieuAsync(khach, maLoai, 45, 46);
        var pQuaNgay = await PhieuAsync(khach, maLoai, 1, 2, coc: true);
        await LuiNgayPhieuAsync(pQuaNgay, 3);
        var coc = (await LayPhieuAsync(p30)).TienCoc;

        var r30 = await Huy(p30);
        Mong("TT-03a hủy trước đúng 30 ngày", r30, HttpStatusCode.OK);
        if (r30.Status == HttpStatusCode.OK)
        {
            KhangBang("TT-03a", true, r30.Data().GetProperty("hoanCoc").GetBoolean(), "hoàn cọc khi đúng 30 ngày");
            KhangBang("TT-03a", coc, r30.Data().GetProperty("soTienHoan").GetDecimal(), "số tiền hoàn");
            KhangBang("TT-03a", 30, r30.Data().GetProperty("soNgayConLai").GetInt32(), "số ngày còn lại");
        }
        var r29 = await Huy(p29);
        Mong("TT-03b hủy trước 29 ngày", r29, HttpStatusCode.OK);
        if (r29.Status == HttpStatusCode.OK)
        {
            KhangBang("TT-03b", false, r29.Data().GetProperty("hoanCoc").GetBoolean(), "không hoàn cọc khi 29 ngày");
            KhangBang("TT-03b", 0m, r29.Data().GetProperty("soTienHoan").GetDecimal(), "số tiền hoàn");
        }
        var b29 = await LayPhieuAsync(p29);
        KhangBang("TT-03c", b29.TienCoc, b29.TienCocGiuLai, "tiền cọc giữ lại khi hủy muộn");
        var rChua = await Huy(pChua);
        Mong("TT-03d hủy phiếu chưa cọc", rChua, HttpStatusCode.OK);
        if (rChua.Status == HttpStatusCode.OK)
        {
            KhangBang("TT-03d", false, rChua.Data().GetProperty("hoanCoc").GetBoolean(), "phiếu chưa cọc không có cọc để hoàn");
            KhangBang("TT-03d", 0m, rChua.Data().GetProperty("soTienHoan").GetDecimal(), "số tiền hoàn");
        }
        var rQua = await Huy(pQuaNgay);
        Mong("TT-03e hủy phiếu đã quá ngày đón", rQua, HttpStatusCode.OK);
        if (rQua.Status == HttpStatusCode.OK) KhangBang("TT-03e", false, rQua.Data().GetProperty("hoanCoc").GetBoolean(), "quá ngày đón không hoàn cọc");

        var h30 = await LayPhieuAsync(p30);
        KhangBang("TT-03f", h30.TienCoc, h30.SoTienHoanCoc, "số tiền hoàn cọc của phiếu được hoàn");
        KhangBang("TT-03g", 0m, (await LayPhieuAsync(p29)).SoTienHoanCoc, "phiếu không hoàn thì số tiền hoàn bằng 0");

        Mong("TT-03h hủy lần hai", await Huy(p30), HttpStatusCode.Conflict, "TRANG_THAI_KHONG_HOP_LE");
        Mong("TT-03i hủy phiếu không tồn tại", await Huy("BK00000000-9999"), HttpStatusCode.NotFound, "KHONG_TIM_THAY_DAT_PHONG");
        MongLoi4xx("TT-03k lý do 501 ký tự", await Huy(await PhieuAsync(khach, maLoai, 51, 52), new { lyDo = new string('x', 501) }));
        MongLoi4xx("TT-03l JSON hỏng", await ThuAsync(HttpMethod.Post, $"{Url}/{await PhieuAsync(khach, maLoai, 52, 53)}/cancel", AuthLeTan, raw: "{lyDo:"));
        var dacBiet = await PhieuAsync(khach, maLoai, 53, 54);
        var hDB = await Huy(dacBiet, new { lyDo = "<script>alert('x')</script> khách bận việc & đổi kế hoạch" });
        Mong("TT-03m lý do chứa ký tự đặc biệt", hDB, HttpStatusCode.OK);
        KhangBang("TT-03m", "<script>alert('x')</script> khách bận việc & đổi kế hoạch", (await LayPhieuAsync(dacBiet)).LyDoHuy, "lý do hủy lưu nguyên văn");
        var khongLyDo = await PhieuAsync(khach, maLoai, 54, 55);
        Mong("TT-03n lễ tân hủy không cần lý do", await ThuAsync(HttpMethod.Post, $"{Url}/{khongLyDo}/cancel", AuthLeTan), HttpStatusCode.OK);

        var (maLoai1, phong1) = await LoaiAsync("TL TT3B", "TL531");
        var pa = await PhieuAsync(khach, maLoai1, 60, 62, coc: true);
        Mong("TT-03o đặt trùng khi phòng đang giữ", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, new { loaiDatPhong = "CA_NHAN", maKhach = khach, ngayDonDuKien = HomNay.AddDays(60), ngayTraDuKien = HomNay.AddDays(62), phongCanDat = new[] { new { maLoai = maLoai1, soLuong = 1 } } }), HttpStatusCode.Conflict);
        await Huy(pa);
        Mong("TT-03p đặt lại sau khi hủy", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, new { loaiDatPhong = "CA_NHAN", maKhach = khach, ngayDonDuKien = HomNay.AddDays(60), ngayTraDuKien = HomNay.AddDays(62), phongCanDat = new[] { new { maLoai = maLoai1, soLuong = 1 } } }), HttpStatusCode.Created);

        var nk = await NhatKyAsync($"q={p30}");
        Khang("TT-03q", nk.Any(x => x.HanhDong == "HUY_DAT_PHONG" && x.TaiKhoan == "letan"), "nhật ký thiếu HUY_DAT_PHONG của letan");
        KetThuc();
    }


    [Fact]
    public async Task LTTT04_DongThoi_HuyVaXacNhanCoc_TienNhatQuan()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await LoaiAsync("TL TT4", "TL541", "TL542", "TL543", "TL544", "TL545", "TL546");
        var khach = await TaoKhachAsync(AuthLeTan, "0388500031");
        var authLeTan2 = await DangNhapAsync("letan2");

        var p = await PhieuAsync(khach, maLoai, 40, 41, coc: true);
        var kq = await ChayDongThoiAsync(5, i => GuiAsync(HttpMethod.Post, $"{Url}/{p}/cancel", i % 2 == 0 ? AuthLeTan : authLeTan2, new { }));
        KhangBang("TT-04a", 1, kq.Count(x => x.Status == HttpStatusCode.OK), "số lần hủy thành công");
        Khang("TT-04a", kq.Where(x => x.Status != HttpStatusCode.OK).All(x => x.Status == HttpStatusCode.Conflict), $"các lần còn lại phải 409:{Environment.NewLine}{MoTa(kq)}");

        for (var lan = 0; lan < 3; lan++)
        {
            var q = await PhieuAsync(khach, maLoai, 41 + lan, 42 + lan);
            var song = await Task.WhenAll(
                GuiAsync(HttpMethod.Post, $"{Url}/{q}/cancel", AuthLeTan, new { }),
                GuiAsync(HttpMethod.Post, $"{Url}/{q}/confirm-deposit", authLeTan2));
            var cuoi = await LayPhieuAsync(q);
            Khang($"TT-04c#{lan}", cuoi.TrangThai is "DA_HUY" or "DA_XAC_NHAN", $"trạng thái cuối bất thường {cuoi.TrangThai}");
            if (cuoi.TrangThai == "DA_HUY")
            {
                var coCoc = !string.IsNullOrEmpty((await DocCsdlAsync(db => db.PhieuDatPhongs.Where(x => x.MaPhieuDat == q).Select(x => x.NguoiNhanCoc).SingleAsync())));
                Khang($"TT-04c#{lan}", coCoc ? cuoi.TienCocGiuLai + cuoi.SoTienHoanCoc == cuoi.TienCoc : cuoi.TienCocGiuLai + cuoi.SoTienHoanCoc == 0, $"phiếu đã hủy: cọc ghi nhận={coCoc}, hoàn={cuoi.SoTienHoanCoc}, giữ={cuoi.TienCocGiuLai} — tiền thu và tiền hoàn/giữ lệch nhau");
                Khang($"TT-04c#{lan}", !(coCoc && cuoi.SoTienHoanCoc == 0 && cuoi.TienCocGiuLai == 0), "đã thu cọc mà khi hủy không hoàn cũng không ghi giữ lại: tiền cọc 'biến mất'");
            }
            Khang($"TT-04c#{lan}", song.Select(r => (int)r.StatusCode).All(c => c is 200 or 409), $"mã trả về bất thường: {string.Join(",", song.Select(r => (int)r.StatusCode))}");
        }
        KetThuc();
    }


    [Fact]
    public async Task LTTT05_KhachKhongDen()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await LoaiAsync("TL TT5", "TL551", "TL552", "TL553", "TL554");
        var khach = await TaoKhachAsync(AuthLeTan, "0388500041");

        var homNay = await PhieuAsync(khach, maLoai, 0, 1, coc: true);
        Mong("TT-05a đúng ngày đón", await ThuAsync(HttpMethod.Post, $"{Url}/{homNay}/no-show", AuthLeTan, new { }), HttpStatusCode.Conflict, "CHUA_QUA_NGAY_DON");
        var tuongLai = await PhieuAsync(khach, maLoai, 10, 11, coc: true);
        Mong("TT-05b chưa tới ngày đón", await ThuAsync(HttpMethod.Post, $"{Url}/{tuongLai}/no-show", AuthLeTan, new { }), HttpStatusCode.Conflict, "CHUA_QUA_NGAY_DON");
        Mong("TT-05c phiếu không tồn tại", await ThuAsync(HttpMethod.Post, $"{Url}/BK00000000-9999/no-show", AuthLeTan, new { }), HttpStatusCode.NotFound);

        var da = await PhieuAsync(khach, maLoai, 1, 2, coc: true);
        var chua = await PhieuAsync(khach, maLoai, 1, 2);
        await LuiNgayPhieuAsync(da, 3);
        await LuiNgayPhieuAsync(chua, 3);
        var coc = (await LayPhieuAsync(da)).TienCoc;
        MongLoi4xx("TT-05d lý do 501 ký tự", await ThuAsync(HttpMethod.Post, $"{Url}/{da}/no-show", AuthLeTan, new { lyDo = new string('x', 501) }));
        var kq = await ThuAsync(HttpMethod.Post, $"{Url}/{da}/no-show", AuthLeTan, new { });
        Mong("TT-05e đánh dấu không đến (đã cọc)", kq, HttpStatusCode.OK);
        var sau = await LayPhieuAsync(da);
        KhangBang("TT-05f", "KHONG_DEN", sau.TrangThai, "trạng thái");
        KhangBang("TT-05f", coc, sau.TienCocGiuLai, "mất cọc: giữ lại toàn bộ");
        KhangBang("TT-05f", 0m, sau.SoTienHoanCoc, "không hoàn cọc");
        KhangBang("TT-05f", "letan", sau.HuyBoi?.Contains("letan") == true || sau.HuyBoi?.Length > 0 ? "letan" : sau.HuyBoi, "ghi người đánh dấu");
        Khang("TT-05f", !string.IsNullOrWhiteSpace(sau.LyDoHuy), "phải có lý do mặc định");
        Mong("TT-05g lặp lại", await ThuAsync(HttpMethod.Post, $"{Url}/{da}/no-show", AuthLeTan, new { }), HttpStatusCode.Conflict);
        Mong("TT-05h hủy phiếu đã không đến", await Huy(da), HttpStatusCode.Conflict);
        Mong("TT-05i xác nhận cọc phiếu không đến", await ThuAsync(HttpMethod.Post, $"{Url}/{da}/confirm-deposit", AuthLeTan), HttpStatusCode.Conflict);

        var kq2 = await ThuAsync(HttpMethod.Post, $"{Url}/{chua}/no-show", AuthLeTan, new { lyDo = "Gọi không liên lạc được" });
        Mong("TT-05j không đến (chưa cọc)", kq2, HttpStatusCode.OK);
        var sau2 = await LayPhieuAsync(chua);
        KhangBang("TT-05k", 0m, sau2.TienCocGiuLai, "chưa cọc nên không giữ tiền");
        KhangBang("TT-05k", "Gọi không liên lạc được", sau2.LyDoHuy, "lý do");

        var ovKhongDen = await ThuAsync(HttpMethod.Get, $"{Url}/{da}/overview", AuthLeTan);
        Khang("TT-05l", ovKhongDen.Data().GetProperty("thaoTac").EnumerateArray().All(x => !x.GetProperty("choPhep").GetBoolean()), "phiếu không đến: không còn thao tác");
        var ds = await TimPhieuAsync("trangThai=KHONG_DEN&q=0388500041");
        Khang("TT-05m", ds.Count >= 2 && ds.All(x => x.TrangThai == "KHONG_DEN"), "lọc theo trạng thái KHONG_DEN");

        var nhan = await PhieuAsync(khach, maLoai, 0, 1, coc: true);
        var phong = (await LayPhieuAsync(nhan)).PhongDaGiu[0].MaPhong;
        var ci = await ThuAsync(HttpMethod.Post, $"{Url}/{nhan}/check-in", AuthLeTan, YeuCauNhanPhong(1, phong));
        if (ci.Status == HttpStatusCode.Created)
        {
            await LuiNgayPhieuAsync(nhan, 2);
            Mong("TT-05n đã nhận phòng", await ThuAsync(HttpMethod.Post, $"{Url}/{nhan}/no-show", AuthLeTan, new { }), HttpStatusCode.Conflict, "KHONG_THE_DANH_DAU_KHONG_DEN");
            Mong("TT-05o hủy phiếu đã nhận phòng", await Huy(nhan), HttpStatusCode.Conflict, "KHONG_THE_HUY_DA_NHAN_PHONG");
            Mong("TT-05p sửa phiếu đã nhận phòng", await ThuAsync(HttpMethod.Put, $"{Url}/{nhan}", AuthLeTan, new { lyDo = "x", ngayTraDuKien = HomNay.AddDays(5) }), HttpStatusCode.Conflict);
            Mong("TT-05q xác nhận cọc phiếu đã nhận phòng", await ThuAsync(HttpMethod.Post, $"{Url}/{nhan}/confirm-deposit", AuthLeTan), HttpStatusCode.Conflict);
        }
        else Loi.Add($"[TT-05n] không dựng được phiếu đã nhận phòng: {(int)ci.Status} {Cat(ci.Raw)}");
        KetThuc();
    }


    [Fact]
    public async Task LTTT06_SuaPhieu_LeTan_VaXemTruoc()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await LoaiAsync("TL TT6", "TL561", "TL562", "TL563");
        var (khacLoai, _) = await LoaiAsync("TL TT6K", "TL564");
        var khach = await TaoKhachAsync(AuthLeTan, "0388500051");
        var p = await PhieuAsync(khach, maLoai, 20, 22);
        var truoc = await LayPhieuAsync(p);

        Mong("TT-06a thiếu lý do", await ThuAsync(HttpMethod.Put, $"{Url}/{p}", AuthLeTan, new { ngayTraDuKien = HomNay.AddDays(23) }), HttpStatusCode.BadRequest);
        Mong("TT-06b lý do khoảng trắng", await ThuAsync(HttpMethod.Put, $"{Url}/{p}", AuthLeTan, new { lyDo = "   ", ngayTraDuKien = HomNay.AddDays(23) }), HttpStatusCode.BadRequest);
        MongLoi4xx("TT-06c lý do 501 ký tự", await ThuAsync(HttpMethod.Put, $"{Url}/{p}", AuthLeTan, new { lyDo = new string('x', 501), ngayTraDuKien = HomNay.AddDays(23) }));
        MongLoi4xx("TT-06d không thay đổi gì", await ThuAsync(HttpMethod.Put, $"{Url}/{p}", AuthLeTan, new { lyDo = "Không đổi" }));
        MongLoi4xx("TT-06e ngày đón quá khứ", await ThuAsync(HttpMethod.Put, $"{Url}/{p}", AuthLeTan, new { lyDo = "x", ngayDonDuKien = HomNay.AddDays(-2) }));
        MongLoi4xx("TT-06f trả trước đón", await ThuAsync(HttpMethod.Put, $"{Url}/{p}", AuthLeTan, new { lyDo = "x", ngayTraDuKien = HomNay.AddDays(19) }));
        MongLoi4xx("TT-06g quá 90 đêm", await ThuAsync(HttpMethod.Put, $"{Url}/{p}", AuthLeTan, new { lyDo = "x", ngayTraDuKien = HomNay.AddDays(200) }));
        MongLoi4xx("TT-06h phòng cũ không thuộc phiếu", await ThuAsync(HttpMethod.Put, $"{Url}/{p}", AuthLeTan, new { lyDo = "x", doiPhong = new[] { new { maPhongCu = "PKHONGCO", maPhongMoi = phongs[2] } } }));
        MongLoi4xx("TT-06i đổi sang phòng khác loại", await ThuAsync(HttpMethod.Put, $"{Url}/{p}", AuthLeTan, new { lyDo = "x", doiPhong = new[] { new { maPhongCu = truoc.PhongDaGiu[0].MaPhong, maPhongMoi = "PTL564" } } }));
        MongLoi4xx("TT-06j đổi vừa phòng vừa loại", await ThuAsync(HttpMethod.Put, $"{Url}/{p}", AuthLeTan, new { lyDo = "x", doiPhong = new[] { new { maPhongCu = truoc.PhongDaGiu[0].MaPhong, maPhongMoi = phongs[2], maLoaiMoi = khacLoai } } }));
        var sau = await LayPhieuAsync(p);
        KhangBang("TT-06k", truoc.NgayTraDuKien, sau.NgayTraDuKien, "các lần sửa lỗi không làm đổi phiếu");

        var xem = await ThuAsync(HttpMethod.Post, $"{Url}/{p}/preview-update", AuthLeTan, new { lyDo = "Khách xin ở thêm", ngayTraDuKien = HomNay.AddDays(24) });
        Mong("TT-06l xem trước", xem, HttpStatusCode.OK);
        KhangBang("TT-06m", truoc.NgayTraDuKien, (await LayPhieuAsync(p)).NgayTraDuKien, "xem trước không lưu");

        var ok = await ThuAsync(HttpMethod.Put, $"{Url}/{p}", AuthLeTan, new { lyDo = "Khách xin ở thêm 2 đêm", ngayTraDuKien = HomNay.AddDays(24) });
        Mong("TT-06o sửa đúng", ok, HttpStatusCode.OK);
        if (ok.Status == HttpStatusCode.OK)
        {
            var b = ok.Doc<BookingDto>()!;
            KhangBang("TT-06p", HomNay.AddDays(24), b.NgayTraDuKien, "ngày trả mới");
            Khang("TT-06p", b.TongTienDuKien > truoc.TongTienDuKien, "tổng tiền phải tăng khi ở thêm");
            KhangBang("TT-06p", Math.Round(b.TongTienDuKien * 0.5m, 0, MidpointRounding.AwayFromZero), b.TienCoc, "cọc tính lại 50% khi chưa thu");
        }
        var daCoc = await PhieuAsync(khach, maLoai, 30, 31, coc: true);
        var cocCu = (await LayPhieuAsync(daCoc)).TienCoc;
        await ThuAsync(HttpMethod.Put, $"{Url}/{daCoc}", AuthLeTan, new { lyDo = "Ở thêm", ngayTraDuKien = HomNay.AddDays(33) });
        KhangBang("TT-06q", cocCu, (await LayPhieuAsync(daCoc)).TienCoc, "cọc đã thu giữ nguyên khi sửa");

        var song = await PhieuAsync(khach, maLoai, 50, 51);
        var tt = await Task.WhenAll(
            GuiAsync(HttpMethod.Put, $"{Url}/{song}", AuthLeTan, new UpdateBookingRequest { LyDo = "Đổi ngày", NgayTraDuKien = HomNay.AddDays(53) }),
            GuiAsync(HttpMethod.Post, $"{Url}/{song}/cancel", AuthLeTan, new { }));
        Khang("TT-06r", tt.All(r => (int)r.StatusCode is 200 or 409 or 400), $"mã trả về bất thường: {string.Join(",", tt.Select(r => (int)r.StatusCode))}");
        var cuoiSong = await LayPhieuAsync(song);
        Khang("TT-06r", cuoiSong.TrangThai is "DA_HUY" or "CHO_XAC_NHAN", $"trạng thái cuối {cuoiSong.TrangThai}");
        KetThuc();
    }


    [Fact]
    public async Task LTTT07_DanhSach_PhanTrangOnDinhVaBoLoc()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await LoaiAsync("TL TT7", "TL571", "TL572", "TL573", "TL574", "TL575", "TL576", "TL577", "TL578", "TL579");
        var khach = await TaoKhachAsync(AuthLeTan, "0388500061");
        var ma = new List<string>();
        for (var i = 0; i < 9; i++) ma.Add(await PhieuAsync(khach, maLoai, 60 + i, 61 + i));

        var cung = new DateTime(2026, 10, 19, 10, 0, 0);
        await SuaCsdlAsync(async db => await db.PhieuDatPhongs.Where(x => ma.Contains(x.MaPhieuDat)).ExecuteUpdateAsync(s => s.SetProperty(x => x.NgayDat, cung)));

        var gap = new List<string>();
        var trang = 1;
        int tongBao = 0;
        while (trang < 20)
        {
            var kq = await ThuAsync(HttpMethod.Get, $"{Url}?pageSize=4&page={trang}&q=0388500061", AuthLeTan);
            Mong($"TT-07a trang {trang}", kq, HttpStatusCode.OK);
            if (kq.Status != HttpStatusCode.OK) break;
            var hang = kq.Doc<List<BookingSummaryDto>>()!;
            tongBao = kq.Json().GetProperty("meta").GetProperty("totalItems").GetInt32();
            if (hang.Count == 0) break;
            gap.AddRange(hang.Select(x => x.MaPhieuDat));
            trang++;
        }
        KhangBang("TT-07b", 9, tongBao, "meta.totalItems");
        KhangBang("TT-07b", 9, gap.Count, "tổng số dòng qua các trang");
        KhangBang("TT-07b", gap.Count, gap.Distinct().Count(), "không dòng nào xuất hiện hai lần giữa các trang (thứ tự phân trang không xác định khi trùng NgayDat)");
        Khang("TT-07b", ma.All(gap.Contains), "mọi phiếu phải xuất hiện đúng một lần: " + string.Join(",", ma.Except(gap)));

        var m = await ThuAsync(HttpMethod.Get, $"{Url}?pageSize=4&page=1&q=0388500061", AuthLeTan);
        if (m.Status == HttpStatusCode.OK)
        {
            KhangBang("TT-07c", 3, m.Json().GetProperty("meta").GetProperty("totalPages").GetInt32(), "tổng số trang (9 dòng / 4)");
            KhangBang("TT-07c", 4, m.Json().GetProperty("meta").GetProperty("pageSize").GetInt32(), "pageSize");
        }
        var ngoai = await ThuAsync(HttpMethod.Get, $"{Url}?pageSize=4&page=99&q=0388500061", AuthLeTan);
        if (ngoai.Status == HttpStatusCode.OK) KhangBang("TT-07d", 0, ngoai.Data().GetArrayLength(), "trang vượt quá cuối trả rỗng");
        var lon = await ThuAsync(HttpMethod.Get, $"{Url}?pageSize=100000&q=0388500061", AuthLeTan);
        if (lon.Status == HttpStatusCode.OK) KhangBang("TT-07e", 100, lon.Json().GetProperty("meta").GetProperty("pageSize").GetInt32(), "pageSize bị kẹp ở 100");

        var theoNgay = await TimPhieuAsync($"q=0388500061&tuNgay={HomNay.AddDays(62):yyyy-MM-dd}&denNgay={HomNay.AddDays(64):yyyy-MM-dd}");
        KhangBang("TT-07f", 3, theoNgay.Count, "lọc ngày đón [62..64]");
        KetThuc();
    }


    [Fact]
    public async Task LTTT08_TimKiemKhongDauVaKhongPhanBietHoaThuong()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await LoaiAsync("TL TT8", "TL581", "TL582");
        var kh = await ThuAsync(HttpMethod.Post, "/api/v1/guests", AuthLeTan, new { hoTen = "Nguyễn Thị Thử Dấu", soDT = "0388500071", cccd = "079188500071" });
        Mong("TT-08 dựng khách", kh, HttpStatusCode.Created);
        var maKhach = kh.Data().GetProperty("maKhach").GetString()!;
        var phieu = await PhieuAsync(maKhach, maLoai, 70, 71);

        foreach (var q in new[] { "Nguyễn Thị Thử Dấu", "nguyễn thị thử dấu", "NGUYỄN THỊ THỬ DẤU", "Nguyen Thi Thu Dau", "nguyen thi thu dau", "thu dau", "0388500071", "388500071" })
        {
            var ds = await ThuAsync(HttpMethod.Get, $"{Url}?pageSize=100&q={Uri.EscapeDataString(q)}", AuthLeTan);
            Khang($"TT-08a đặt phòng q='{q}'", ds.Status == HttpStatusCode.OK && ds.Doc<List<BookingSummaryDto>>()!.Any(x => x.MaPhieuDat == phieu), "tìm phiếu đặt phòng không ra");
            var g = await ThuAsync(HttpMethod.Get, $"/api/v1/guests?q={Uri.EscapeDataString(q)}", AuthLeTan);
            Khang($"TT-08b khách q='{q}'", g.Status == HttpStatusCode.OK && g.Data().EnumerateArray().Any(x => x.GetProperty("maKhach").GetString() == maKhach), "tìm khách không ra");
        }
        var thuong = await ThuAsync(HttpMethod.Get, $"{Url}?pageSize=100&q={phieu.ToLowerInvariant()}", AuthLeTan);
        Khang("TT-08c", thuong.Status == HttpStatusCode.OK && thuong.Doc<List<BookingSummaryDto>>()!.Any(x => x.MaPhieuDat == phieu), "tìm mã phiếu viết thường không ra");
        KetThuc();
    }
}
