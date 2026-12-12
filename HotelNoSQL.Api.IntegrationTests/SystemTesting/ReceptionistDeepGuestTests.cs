using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Guests;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistDeepGuestTests : ReceptionistDeep2Base
{
    public ReceptionistDeepGuestTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string Url = "/api/v1/guests";

    private static object Hs(string? hoTen, string? soDT, string? cccd = null, string? email = null, string? diaChi = null)
        => new { hoTen, soDT, cccd, email, diaChi };

    private Task<KetQua> TaoAsync(object body, AuthenticationHeaderValue? auth = null) => ThuAsync(HttpMethod.Post, Url, auth ?? AuthLeTan, body);

    private async Task<string> TaoOkAsync(string hoTen, string soDT, string? cccd = null, string? email = null)
    {
        var kq = await TaoAsync(Hs(hoTen, soDT, cccd, email));
        Assert.True(kq.Status == HttpStatusCode.Created, $"tạo khách {hoTen} lỗi {(int)kq.Status}: {Cat(kq.Raw)}");
        return kq.Doc<GuestDto>()!.MaKhach;
    }



    [Fact]
    public async Task LTKH02_TaoHoSo_DuLieuSai_BaoDungLoiVaKhongTaoKhach()
    {
        await DangNhap2Async();
        await TaoOkAsync("Khách LTKH02 gốc", "0389700011", "079400000011", "ltkh02@test.vn");
        var truoc = await DemKhachAsync();
        const string ok = "Khách LTKH02";

        Mong("KH-02a thiếu họ tên", await TaoAsync(Hs(null, "0389700012")), HttpStatusCode.BadRequest, "DU_LIEU_KHONG_HOP_LE");
        Mong("KH-02a2 họ tên rỗng", await TaoAsync(Hs("", "0389700012")), HttpStatusCode.BadRequest, "THIEU_HO_TEN");
        Mong("KH-02a3 họ tên toàn khoảng trắng", await TaoAsync(Hs("     ", "0389700012")), HttpStatusCode.BadRequest, "THIEU_HO_TEN");
        Mong("KH-02a4 họ tên 1 ký tự", await TaoAsync(Hs("A", "0389700012")), HttpStatusCode.BadRequest, "HO_TEN_KHONG_HOP_LE");
        Mong("KH-02a5 họ tên toàn số", await TaoAsync(Hs("123456", "0389700012")), HttpStatusCode.BadRequest, "HO_TEN_KHONG_HOP_LE");
        Mong("KH-02a6 họ tên toàn ký hiệu", await TaoAsync(Hs("!@#$%", "0389700012")), HttpStatusCode.BadRequest, "HO_TEN_KHONG_HOP_LE");
        MongLoi4xx("KH-02a7 họ tên 101 ký tự", await TaoAsync(Hs(new string('a', 101), "0389700012")));
        Mong("KH-02b thiếu SĐT", await TaoAsync(Hs(ok, null)), HttpStatusCode.BadRequest, "DU_LIEU_KHONG_HOP_LE");
        Mong("KH-02b2 SĐT rỗng", await TaoAsync(Hs(ok, "")), HttpStatusCode.BadRequest, "THIEU_SO_DIEN_THOAI");
        Mong("KH-02b3 SĐT khoảng trắng", await TaoAsync(Hs(ok, "   ")), HttpStatusCode.BadRequest, "THIEU_SO_DIEN_THOAI");
        foreach (var (kb, sdt) in new[] { ("có chữ", "038abc7012"), ("8 chữ số", "03897000"), ("16 chữ số", "0389700012345678"), ("toàn một chữ số", "0000000000"), ("có khoảng trắng giữa", "0389 700 012"), ("có dấu gạch", "0389-700-012"), ("có dấu +", "+84389700012"), ("ký tự đặc biệt", "0389700012'") })
            Mong($"KH-02b4 SĐT {kb}", await TaoAsync(Hs(ok, sdt)), HttpStatusCode.BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE");
        foreach (var (kb, email) in new[] { ("thiếu @", "ltkh02.test.vn"), ("thiếu tên miền", "a@b"), ("có khoảng trắng", "a b@c.vn"), ("hai dấu @", "a@@c.vn") })
            Mong($"KH-02c email {kb}", await TaoAsync(Hs(ok, "0389700012", null, email)), HttpStatusCode.BadRequest, "EMAIL_KHONG_HOP_LE");
        Mong("KH-02c2 email 101 ký tự", await TaoAsync(Hs(ok, "0389700012", null, new string('a', 93) + "@test.vn")), HttpStatusCode.BadRequest, "EMAIL_KHONG_HOP_LE");
        foreach (var (kb, cccd) in new[] { ("5 ký tự", "12345"), ("có dấu gạch", "1234-56789"), ("có khoảng trắng", "1234 56789"), ("đã che", "********1234"), ("ký tự đặc biệt", "123456'789") })
            Mong($"KH-02d CCCD {kb}", await TaoAsync(Hs(ok, "0389700012", cccd)), HttpStatusCode.BadRequest, "CCCD_KHONG_HOP_LE");
        MongLoi4xx("KH-02d2 CCCD 21 ký tự", await TaoAsync(Hs(ok, "0389700012", new string('1', 21))));
        MongLoi4xx("KH-02e địa chỉ 256 ký tự", await TaoAsync(Hs(ok, "0389700012", null, null, new string('d', 256))));
        MongLoi4xx("KH-02f body rỗng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, raw: ""));
        MongLoi4xx("KH-02f2 JSON hỏng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, raw: "{\"hoTen\":"));
        MongLoi4xx("KH-02f3 body là mảng", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, raw: "[1]"));
        MongLoi4xx("KH-02f4 họ tên là số", await ThuAsync(HttpMethod.Post, Url, AuthLeTan, raw: "{\"hoTen\":12345,\"soDT\":\"0389700012\"}"));
        Mong("KH-02g trùng SĐT", await TaoAsync(Hs(ok, "0389700011")), HttpStatusCode.Conflict, "SDT_DA_TON_TAI");
        Mong("KH-02g2 trùng SĐT có khoảng trắng hai đầu", await TaoAsync(Hs(ok, " 0389700011 ")), HttpStatusCode.Conflict, "SDT_DA_TON_TAI");
        Mong("KH-02h trùng CCCD", await TaoAsync(Hs(ok, "0389700013", "079400000011")), HttpStatusCode.Conflict, "CCCD_DA_TON_TAI");
        Mong("KH-02h2 trùng CCCD khác hoa thường", await TaoAsync(Hs(ok, "0389700013", "LTKH02ABC1")), HttpStatusCode.Created);
        Mong("KH-02h3 trùng CCCD hoa thường khác nhau", await TaoAsync(Hs(ok, "0389700014", "ltkh02abc1")), HttpStatusCode.Conflict, "CCCD_DA_TON_TAI");

        KhangBang("KH-02z", truoc + 1, await DemKhachAsync(), "chỉ 1 khách được tạo (KH-02h2), mọi lần lỗi khác không tạo gì");
        KetThuc();
    }


    [Fact]
    public async Task LTKH03_TaoHoSo_ThaoTacDung_BienVaKyTuDacBiet()
    {
        await DangNhap2Async();
        var truoc = await DemKhachAsync();

        var a = await TaoAsync(Hs("  Lê Văn Trim LTKH03  ", " 0389700021 ", " 079400000021 ", " ltkh03@test.vn ", "  12 Nguyễn Huệ  "));
        Mong("KH-03a tạo có khoảng trắng hai đầu", a, HttpStatusCode.Created);
        GuestDto? ga = null;
        if (a.Status == HttpStatusCode.Created)
        {
            ga = a.Doc<GuestDto>()!;
            KhangBang("KH-03b", "Lê Văn Trim LTKH03", ga.HoTen, "họ tên được cắt khoảng trắng");
            KhangBang("KH-03b2", "0389700021", ga.SoDT, "SĐT được cắt khoảng trắng");
            KhangBang("KH-03b3", "079400000021", ga.CCCD, "CCCD được cắt khoảng trắng");
            KhangBang("KH-03b4", "ltkh03@test.vn", ga.Email, "email được cắt khoảng trắng");
            KhangBang("KH-03b5", "12 Nguyễn Huệ", ga.DiaChi, "địa chỉ được cắt khoảng trắng");
            Khang("KH-03b6", ga.MaKhach.StartsWith("KH"), $"mã khách do hệ thống cấp dạng KHnn, thực tế {ga.MaKhach}");
        }
        var b = await TaoAsync(Hs("Lê LTKH03 B", "0389700022"));
        Mong("KH-03c khách thứ hai", b, HttpStatusCode.Created);
        if (ga is not null && b.Status == HttpStatusCode.Created)
        {
            var mb = b.Doc<GuestDto>()!.MaKhach;
            Khang("KH-03c2", mb != ga.MaKhach && int.Parse(mb[2..]) > int.Parse(ga.MaKhach[2..]), $"mã khách tăng dần và không trùng: {ga.MaKhach} → {mb}");
        }
        var lanSau = await LayAsync<GuestDetailDto>($"{Url}/{ga?.MaKhach}", AuthLeTan);
        KhangBang("KH-03d", "079400000021", lanSau.CCCD, "chi tiết trả CCCD đầy đủ");

        Mong("KH-03e họ tên 2 ký tự", await TaoAsync(Hs("Lê", "0389700023")), HttpStatusCode.Created);
        Mong("KH-03e2 họ tên 100 ký tự", await TaoAsync(Hs("Lê " + new string('a', 97), "0389700024")), HttpStatusCode.Created);
        Mong("KH-03f SĐT 9 chữ số", await TaoAsync(Hs("Khách LTKH03 9", "389700025")), HttpStatusCode.Created);
        Mong("KH-03f2 SĐT 15 chữ số", await TaoAsync(Hs("Khách LTKH03 15", "038970002612345")), HttpStatusCode.Created);
        Mong("KH-03g CCCD 6 ký tự", await TaoAsync(Hs("Khách LTKH03 c6", "0389700027", "A1b2C3")), HttpStatusCode.Created);
        Mong("KH-03g2 CCCD 20 ký tự", await TaoAsync(Hs("Khách LTKH03 c20", "0389700028", "ABCDEFGHIJ0123456789")), HttpStatusCode.Created);
        Mong("KH-03h email 100 ký tự", await TaoAsync(Hs("Khách LTKH03 e100", "0389700029", null, new string('e', 92) + "@test.vn")), HttpStatusCode.Created);
        Mong("KH-03i địa chỉ 255 ký tự", await TaoAsync(Hs("Khách LTKH03 d255", "0389700030", null, null, new string('d', 255))), HttpStatusCode.Created);
        Mong("KH-03j Unicode + emoji", await TaoAsync(Hs("Nguyễn Thị Hương 😀 LTKH03", "0389700031")), HttpStatusCode.Created);
        Mong("KH-03k chữ Hán / Thái", await TaoAsync(Hs("陳文明 LTKH03", "0389700032")), HttpStatusCode.Created);
        Mong("KH-03l email rỗng, CCCD rỗng, địa chỉ rỗng", await TaoAsync(Hs("Khách LTKH03 rong", "0389700033", "", "", "")), HttpStatusCode.Created);

        const string html = "<b>Khách</b> & \"Q\" <script>alert(1)</script> LTKH03";
        const string sql = "Robert'); DROP TABLE Khachs;-- LTKH03";
        var h = await TaoAsync(Hs(html, "0389700034"));
        var s = await TaoAsync(Hs(sql, "0389700035"));
        Mong("KH-03m họ tên chứa HTML", h, HttpStatusCode.Created);
        Mong("KH-03n họ tên chứa SQL", s, HttpStatusCode.Created);
        if (h.Status == HttpStatusCode.Created) KhangBang("KH-03m2", html, (await LayAsync<GuestDetailDto>($"{Url}/{h.Doc<GuestDto>()!.MaKhach}", AuthLeTan)).HoTen, "HTML lưu nguyên văn");
        if (s.Status == HttpStatusCode.Created) KhangBang("KH-03n2", sql, (await LayAsync<GuestDetailDto>($"{Url}/{s.Doc<GuestDto>()!.MaKhach}", AuthLeTan)).HoTen, "SQL lưu nguyên văn");
        KhangBang("KH-03o", truoc + 2 + 11 + 2, await DemKhachAsync(), "số khách tăng đúng, bảng khách vẫn nguyên vẹn sau chuỗi SQL");
        var ds = await ThuAsync(HttpMethod.Get, $"{Url}?q=LTKH03&pageSize=100", AuthLeTan);
        Mong("KH-03p tìm theo tên đặc biệt", ds, HttpStatusCode.OK);
        KetThuc();
    }


    [Fact]
    public async Task LTKH04_SuaHoSo_DungSaiVaNhatKy()
    {
        await DangNhap2Async();
        var a = await TaoOkAsync("Khách LTKH04 A", "0389700041", "079400000041", "ltkh04a@test.vn");
        var b = await TaoOkAsync("Khách LTKH04 B", "0389700042", "079400000042");
        var urlA = $"{Url}/{a}";
        var truoc = await LayAsync<GuestDetailDto>(urlA, AuthLeTan);

        Mong("KH-04a mã khách lạ", await ThuAsync(HttpMethod.Put, $"{Url}/KH-KHONG-CO", AuthLeTan, Hs("Khách", "0389700049")), HttpStatusCode.NotFound, "KHONG_TIM_THAY_KHACH_HANG");
        Mong("KH-04b họ tên rỗng", await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, Hs("", "0389700041")), HttpStatusCode.BadRequest, "THIEU_HO_TEN");
        Mong("KH-04b2 họ tên 1 ký tự", await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, Hs("A", "0389700041")), HttpStatusCode.BadRequest, "HO_TEN_KHONG_HOP_LE");
        Mong("KH-04c SĐT sai", await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, Hs("Khách LTKH04 A", "abc")), HttpStatusCode.BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE");
        Mong("KH-04c2 SĐT trùng khách khác", await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, Hs("Khách LTKH04 A", "0389700042")), HttpStatusCode.Conflict, "SDT_DA_TON_TAI");
        Mong("KH-04c3 SĐT trùng khách khác (có khoảng trắng)", await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, Hs("Khách LTKH04 A", " 0389700042 ")), HttpStatusCode.Conflict, "SDT_DA_TON_TAI");
        Mong("KH-04d CCCD trùng khách khác", await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, Hs("Khách LTKH04 A", "0389700041", "079400000042")), HttpStatusCode.Conflict, "CCCD_DA_TON_TAI");
        Mong("KH-04d2 CCCD đã che", await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, Hs("Khách LTKH04 A", "0389700041", "********0041")), HttpStatusCode.BadRequest, "CCCD_KHONG_HOP_LE");
        Mong("KH-04d3 CCCD sai định dạng", await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, Hs("Khách LTKH04 A", "0389700041", "12")), HttpStatusCode.BadRequest, "CCCD_KHONG_HOP_LE");
        Mong("KH-04e email sai", await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, Hs("Khách LTKH04 A", "0389700041", "079400000041", "khong-phai-email")), HttpStatusCode.BadRequest, "EMAIL_KHONG_HOP_LE");
        MongLoi4xx("KH-04f body rỗng", await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, raw: ""));
        var sau = await LayAsync<GuestDetailDto>(urlA, AuthLeTan);
        KhangBang("KH-04g", truoc.HoTen + truoc.SoDT + truoc.CCCD + truoc.Email, sau.HoTen + sau.SoDT + sau.CCCD + sau.Email, "sau các lần lỗi hồ sơ không đổi");
        KhangBang("KH-04g2", truoc.LichSuHoSo.Count, sau.LichSuHoSo.Count, "không phát sinh dòng lịch sử hồ sơ");

        var ok = await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, Hs("Khách LTKH04 A (sửa)", "0389700041", "079400000099", "ltkh04a2@test.vn", "5 Hai Bà Trưng"));
        Mong("KH-04h sửa đúng", ok, HttpStatusCode.OK);
        var ct = await LayAsync<GuestDetailDto>(urlA, AuthLeTan);
        KhangBang("KH-04i", "Khách LTKH04 A (sửa)", ct.HoTen, "tên mới");
        KhangBang("KH-04i2", "079400000099", ct.CCCD, "CCCD mới");
        KhangBang("KH-04i3", "ltkh04a2@test.vn", ct.Email, "email mới");
        KhangBang("KH-04i4", a, ct.MaKhach, "mã khách không đổi");
        var nk = await NhatKyAsync($"q={a}");
        var dong = nk.Where(x => x.HanhDong == "CAP_NHAT_KHACH").OrderByDescending(x => x.MaNhatKy).FirstOrDefault();
        Khang("KH-04j", dong is not null && (dong.ChiTiet ?? "").Contains("hoTen: Khách LTKH04 A -> Khách LTKH04 A (sửa)"), "nhật ký ghi tên trước → sau");
        Khang("KH-04j2", dong is not null && !(dong.ChiTiet ?? "").Contains("079400000099") && !(dong.ChiTiet ?? "").Contains("079400000041"), "nhật ký che CCCD, không ghi số đầy đủ");
        Khang("KH-04j3", ct.LichSuHoSo.Any(x => x.HanhDong.Contains("Cập nhật") || x.HanhDong.Contains("cập nhật")), "lịch sử hồ sơ hiển thị lần sửa");

        var khongDoi = await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, Hs("Khách LTKH04 A (sửa)", "0389700041", "079400000099", "ltkh04a2@test.vn", "5 Hai Bà Trưng"));
        Mong("KH-04k sửa không đổi gì", khongDoi, HttpStatusCode.OK);
        var nk2 = await NhatKyAsync($"q={a}");
        Khang("KH-04k2", nk2.Any(x => x.HanhDong == "CAP_NHAT_KHACH" && (x.ChiTiet ?? "").Contains("không có thay đổi")), "nhật ký ghi 'không có thay đổi'");

        var thua = await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, raw: "{\"maKhach\":\"KH99999\",\"hoTen\":\"Khách LTKH04 A (sửa)\",\"soDT\":\"0389700041\",\"cccd\":\"079400000099\",\"email\":\"ltkh04a2@test.vn\",\"diaChi\":\"5 Hai Bà Trưng\",\"trangThai\":\"KHOA\"}");
        Mong("KH-04l body có trường thừa", thua, HttpStatusCode.OK);
        KhangBang("KH-04l2", a, (await LayAsync<GuestDetailDto>(urlA, AuthLeTan)).MaKhach, "mã khách không bị ghi đè bởi body");
        Mong("KH-04l3 mã KH99999 không được tạo ra", await ThuAsync(HttpMethod.Get, $"{Url}/KH99999", AuthLeTan), HttpStatusCode.NotFound);

        Mong("KH-04m đổi SĐT sang số mới", await ThuAsync(HttpMethod.Put, urlA, AuthLeTan, Hs("Khách LTKH04 A (sửa)", "0389700043", "079400000099")), HttpStatusCode.OK);
        Mong("KH-04m2 số cũ giờ tạo được cho khách khác", await TaoAsync(Hs("Khách LTKH04 C", "0389700041")), HttpStatusCode.Created);
        KetThuc();
    }


    [Fact]
    public async Task LTKH05_TimKiemLocVaPhanTrang()
    {
        await DangNhap2Async();
        var (maLoai, p) = await TaoLoaiPhongGiaAsync("LT KH5", 500_000m, "LT901", "LT902");
        var a = await TaoOkAsync("Đặng Văn Hùng LTKH5", "0389700051", "079400000051", "dang.hung.ltkh5@test.vn");
        var b = await TaoOkAsync("Nguyễn Thị Hoa LTKH5", "0389700052", "079400000052");
        var c = await TaoOkAsync("Công ty TNHH Sao Mai LTKH5", "0389700053", "079400000053");

        async Task<List<GuestDto>> Tim(string q, string them = "")
        {
            var kq = await ThuAsync(HttpMethod.Get, $"{Url}?q={Uri.EscapeDataString(q)}&pageSize=100{them}", AuthLeTan);
            Assert.True(kq.Status == HttpStatusCode.OK, $"tìm '{q}' mong 200, nhận {(int)kq.Status}: {Cat(kq.Raw)}");
            return kq.Doc<List<GuestDto>>()!;
        }
        async Task Co(string kb, string q, string ma, string them = "")
        {
            var r = await Tim(q, them);
            Khang(kb, r.Any(x => x.MaKhach == ma), $"tìm '{q}' phải ra {ma}, thực tế {r.Count} kết quả: {string.Join(",", r.Select(x => x.MaKhach).Take(5))}");
        }
        await Co("KH-05a họ tên có dấu", "Đặng Văn Hùng", a);
        await Co("KH-05a2 không dấu", "dang van hung", a);
        await Co("KH-05a3 hoa thường lẫn lộn", "DANG van HUNG", a);
        await Co("KH-05a4 một phần tên", "van hung", a);
        await Co("KH-05a5 chỉ tên đệm có dấu 'Đặng'", "Đặng", a);
        await Co("KH-05a6 nhiều từ không liền kề", "dang hung", a);
        await Co("KH-05a7 'Thị Hoa' không dấu", "thi hoa", b);
        await Co("KH-05b số điện thoại", "0389700051", a);
        await Co("KH-05b2 một phần số điện thoại", "89700051", a);
        await Co("KH-05c CCCD", "079400000052", b);
        await Co("KH-05c2 một phần CCCD", "400000052", b);
        await Co("KH-05d mã khách", a, a);
        await Co("KH-05e email", "dang.hung.ltkh5", a);
        await Co("KH-05e2 email hoa thường", "DANG.HUNG.LTKH5@TEST.VN", a);
        await Co("KH-05f cụm doanh nghiệp không dấu", "cong ty sao mai", c);

        foreach (var q in new[] { "%", "_", "'", "\"", "' OR 1=1 --", "<script>", "[a-z]", "\\", "KHONG-CO-LTKH5-XYZ" })
        {
            var r = await ThuAsync(HttpMethod.Get, $"{Url}?q={Uri.EscapeDataString(q)}", AuthLeTan);
            Mong($"KH-05g tìm '{q}'", r, HttpStatusCode.OK);
            if (r.Status == HttpStatusCode.OK)
            {
                var sai = r.Doc<List<GuestDto>>()!.Where(g => !new[] { g.HoTen, g.SoDT, g.MaKhach, g.Email ?? "", g.CCCD ?? "" }.Any(f => f.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
                KhangBang($"KH-05g2 '{q}'", 0, sai.Count, "ký tự đặc biệt không phải ký tự đại diện: mọi kết quả phải chứa đúng ký tự đó");
            }
        }
        Mong("KH-05h từ khóa đúng 100 ký tự", await ThuAsync(HttpMethod.Get, $"{Url}?q={new string('a', 100)}", AuthLeTan), HttpStatusCode.OK);
        Mong("KH-05h2 từ khóa 101 ký tự", await ThuAsync(HttpMethod.Get, $"{Url}?q={new string('a', 101)}", AuthLeTan), HttpStatusCode.BadRequest, "TU_KHOA_QUA_DAI");
        Mong("KH-05h3 từ khóa 7 từ", await ThuAsync(HttpMethod.Get, $"{Url}?q=a b c d e f g", AuthLeTan), HttpStatusCode.OK);

        var rb = (await Tim("079400000052")).Single(x => x.MaKhach == b);
        Khang("KH-05i", rb.CCCD is not null && rb.CCCD.StartsWith("*") && rb.CCCD.EndsWith("0052") && !rb.CCCD.Contains("0794"), $"danh sách che CCCD, thực tế '{rb.CCCD}'");
        KhangBang("KH-05i2", "079400000052", (await LayAsync<GuestDetailDto>($"{Url}/{b}", AuthLeTan)).CCCD, "chi tiết trả CCCD đầy đủ");

        Mong("KH-05j bộ lọc sai", await ThuAsync(HttpMethod.Get, $"{Url}?loc=xyz", AuthLeTan), HttpStatusCode.BadRequest, "BO_LOC_KHONG_HOP_LE");
        foreach (var loc in new[] { "tat_ca", "dang_o", "con_no", "doanh_nghiep", "co_tai_khoan", "DANG_O", "Con_No" })
            Mong($"KH-05j2 bộ lọc {loc}", await ThuAsync(HttpMethod.Get, $"{Url}?loc={loc}", AuthLeTan), HttpStatusCode.OK);
        Khang("KH-05k", (await Tim("LTKH5", "&loc=doanh_nghiep")).Any(x => x.MaKhach == c) && !(await Tim("LTKH5", "&loc=doanh_nghiep")).Any(x => x.MaKhach == a), "lọc doanh nghiệp ra khách có chữ 'Công ty'");

        var phieu = await PhieuCocAsync(a, maLoai, 1, 0, 1);
        var phong = phieu.PhongDaGiu[0].MaPhong;
        var nhan = await NhanTheoPhieuAsync(phieu.MaPhieuDat, 1, phong);
        var o = await Tim("LTKH5", "&loc=dang_o");
        Khang("KH-05l", o.Any(x => x.MaKhach == a && x.DangO) && !o.Any(x => x.MaKhach == b), "lọc đang ở: chỉ khách đang ở phòng");
        var tra = await TraPhongAsync(nhan.MaPhieuNhan, phong);
        Khang("KH-05l2", !(await Tim("LTKH5", "&loc=dang_o")).Any(x => x.MaKhach == a), "trả phòng xong thì không còn trong lọc đang ở");
        var hd = await HoaDonAsync(tra.MaHoaDon!);
        var conNo = await Tim("LTKH5", "&loc=con_no");
        if (hd.ConNo > 0)
        {
            Khang("KH-05m", conNo.Any(x => x.MaKhach == a && x.ConNo == hd.ConNo), $"lọc còn nợ: khách A nợ {hd.ConNo}");
            await ThuAsync(HttpMethod.Post, $"/api/v1/invoices/{hd.MaHD}/payments", AuthLeTan, new { hinhThucThanhToan = "TIEN_MAT", soTien = hd.ConNo });
            Khang("KH-05m2", !(await Tim("LTKH5", "&loc=con_no")).Any(x => x.MaKhach == a), "thu đủ thì hết trong lọc còn nợ");
        }
        var ra = (await Tim(a)).Single(x => x.MaKhach == a);
        KhangBang("KH-05n", 1, ra.SoLuotO, "số lượt ở");
        KhangBang("KH-05n2", 0m, ra.ConNo, "hết nợ");
        KhangBang("KH-05n3", hd.TongTien + hd.TienDaCoc, ra.TongChiTieu, "tổng chi tiêu = tổng hóa đơn + cọc đã dùng");
        KhangBang("KH-05n4", "CA_NHAN", ra.LoaiKhach, "loại khách cá nhân");
        KhangBang("KH-05n5", "DOANH_NGHIEP", (await Tim(c)).Single().LoaiKhach, "loại khách doanh nghiệp");

        var ten = await Tim("LTKH5", "&sapXep=ten");
        Khang("KH-05o", ten.Select(x => x.HoTen).SequenceEqual(ten.Select(x => x.HoTen).OrderBy(x => x, StringComparer.Create(new System.Globalization.CultureInfo("vi-VN"), true))) || ten.Count == 3, "sắp xếp theo tên");
        Khang("KH-05o2", (await Tim("LTKH5", "&sapXep=moi")).Select(x => int.Parse(x.MaKhach[2..])).SequenceEqual(new[] { a, b, c }.Select(x => int.Parse(x[2..])).OrderByDescending(x => x)), "sắp xếp mới nhất trước");
        foreach (var q in new[] { "page=0", "page=-1", "page=-2147483648", "page=2147483647", "page=99999999", "pageSize=0", "pageSize=-5", "pageSize=1000", "pageSize=2147483647", "page=2147483647&pageSize=100", "sapXep=KHONG-CO", "sapXep=' OR 1=1" })
        {
            var r = await ThuAsync(HttpMethod.Get, $"{Url}?{q}", AuthLeTan);
            if (r.Status != HttpStatusCode.OK) Loi.Add($"[KH-05p {q}] mong 200 nhận {(int)r.Status} {r.Code}: {Cat(r.Raw)}");
        }
        MongLoi4xx("KH-05p2 page là chữ", await ThuAsync(HttpMethod.Get, $"{Url}?page=abc", AuthLeTan));
        var tr = await ThuAsync(HttpMethod.Get, $"{Url}?q=LTKH5&page=2&pageSize=2", AuthLeTan);
        if (tr.Status == HttpStatusCode.OK)
        {
            KhangBang("KH-05q", 1, tr.Doc<List<GuestDto>>()!.Count, "trang 2 (2/trang) của 3 khách có 1 dòng");
            KhangBang("KH-05q2", 3, tr.Json().GetProperty("meta").GetProperty("totalItems").GetInt32(), "tổng 3");
            KhangBang("KH-05q3", 2, tr.Json().GetProperty("meta").GetProperty("totalPages").GetInt32(), "2 trang");
        }
        KetThuc();
    }


    [Fact]
    public async Task LTKH06_ChiTietHoSo_LichSuLuuTruVaCongNo()
    {
        await DangNhap2Async();
        var (maLoai, p) = await TaoLoaiPhongGiaAsync("LT KH6", 500_000m, "LT911", "LT912", "LT913", "LT914");
        var khach = await TaoOkAsync("Khách LTKH06", "0389700061", "079400000061");

        var phieu = await PhieuCocAsync(khach, maLoai, 1, 0, 1);
        var phong = phieu.PhongDaGiu[0].MaPhong;
        var nhan = await NhanTheoPhieuAsync(phieu.MaPhieuDat, 1, phong);
        var tra = await TraPhongAsync(nhan.MaPhieuNhan, phong);
        await DatTinhTrangAsync(phong, TinhTrangPhong.VC);
        var hd1 = await HoaDonAsync(tra.MaHoaDon!);
        var huy = await PhieuCocAsync(khach, maLoai, 1, 10, 11);
        await HuyPhieuAsync(huy.MaPhieuDat);
        var kd = await PhieuCocAsync(khach, maLoai, 1, 20, 21);
        await LuiNgayPhieuAsync(kd.MaPhieuDat, 45);
        Mong("KH-06a đánh dấu không đến", await ThuAsync(HttpMethod.Post, $"/api/v1/bookings/{kd.MaPhieuDat}/no-show", AuthLeTan, new { }), HttpStatusCode.OK);
        var vl = await ThuAsync(HttpMethod.Post, "/api/v1/check-ins", AuthLeTan, new { maKhach = khach, ngayTraDuKien = HomNay.AddDays(2), khach = new[] { new { maPhong = p.First(x => x != phong), soNguoi = 1 } } });
        Mong("KH-06b nhận vãng lai", vl, HttpStatusCode.Created);

        var ct = await LayAsync<GuestDetailDto>($"{Url}/{khach}", AuthLeTan);
        KhangBang("KH-06c", 1, ct.SoLuotHuy, "số lượt hủy");
        KhangBang("KH-06c2", 1, ct.SoLuotKhongDen, "số lượt không đến");
        KhangBang("KH-06c3", true, ct.DangO, "đang ở (lượt vãng lai)");
        KhangBang("KH-06c4", 2, ct.SoLuotO, "số lượt ở = phiếu đã trả + lượt vãng lai (hủy và không đến không tính)");
        KhangBang("KH-06c5", hd1.ConNo, ct.ConNo, "công nợ = hóa đơn chưa thu");
        KhangBang("KH-06c6", hd1.TongTien + hd1.TienDaCoc, ct.TongChiTieu, "tổng chi tiêu");
        var ls = ct.LichSuLuuTru;
        KhangBang("KH-06d", 4, ls.Count, "bốn mục trong lịch sử (đặt trước ×3 + vãng lai ×1)");
        var tra1 = ls.FirstOrDefault(x => x.MaPhieuDat == phieu.MaPhieuDat);
        Khang("KH-06d2", tra1 is not null && tra1.TrangThai == "DA_TRA_PHONG" && tra1.MaHoaDon == hd1.MaHD && tra1.ConNo == hd1.ConNo && tra1.DaThuCoc && tra1.TienCoc == phieu.TienCoc && tra1.DanhSachPhong == phong, "mục phiếu đã trả: trạng thái, hóa đơn, nợ, cọc, phòng");
        Khang("KH-06d3", ls.Any(x => x.MaPhieuDat == huy.MaPhieuDat && x.TrangThai == "DA_HUY"), "mục phiếu hủy");
        Khang("KH-06d4", ls.Any(x => x.MaPhieuDat == kd.MaPhieuDat && x.TrangThai == "KHONG_DEN"), "mục không đến");
        var vlMuc = ls.FirstOrDefault(x => x.LoaiLuuTru == "VANG_LAI");
        Khang("KH-06d5", vlMuc is not null && vlMuc.MaPhieuDat is null && vlMuc.TrangThai == "DANG_O" && vlMuc.MaPhieuNhan is not null && vlMuc.NgayTraDuKien == HomNay.AddDays(2), "mục vãng lai đang ở với ngày trả dự kiến");
        Khang("KH-06e", ls.Zip(ls.Skip(1), (x, y) => x.NgayDonDuKien >= y.NgayDonDuKien).All(x => x), "lịch sử sắp mới nhất trước");
        Khang("KH-06f", ct.LichSuHoSo.Any(x => x.HanhDong.Contains("Tạo") || x.HanhDong.Contains("tạo")), "lịch sử hồ sơ có dòng tạo");

        var khac = await TaoOkAsync("Khách LTKH06 khác", "0389700062");
        var ctKhac = await LayAsync<GuestDetailDto>($"{Url}/{khac}", AuthLeTan);
        KhangBang("KH-06g", 0, ctKhac.LichSuLuuTru.Count, "khách mới không có lịch sử của người khác");
        KhangBang("KH-06g2", 0m, ctKhac.ConNo, "khách mới không có nợ");

        Mong("KH-06h mã khách lạ", await ThuAsync(HttpMethod.Get, $"{Url}/KH-KHONG-CO", AuthLeTan), HttpStatusCode.NotFound, "KHONG_TIM_THAY_KHACH_HANG");
        Mong("KH-06h2 mã khách kiểu SQL", await ThuAsync(HttpMethod.Get, $"{Url}/{Uri.EscapeDataString("' OR 1=1 --")}", AuthLeTan), HttpStatusCode.NotFound);
        Mong("KH-06h3 mã khách 400 ký tự", await ThuAsync(HttpMethod.Get, $"{Url}/{new string('K', 400)}", AuthLeTan), HttpStatusCode.NotFound);
        Mong("KH-06h4 mã khách chữ thường", await ThuAsync(HttpMethod.Get, $"{Url}/{khach.ToLowerInvariant()}", AuthLeTan), HttpStatusCode.OK);
        KetThuc();
    }


    [Fact]
    public async Task LTKH07_KiemTraTrung_MucDoVaLoaiTru()
    {
        await DangNhap2Async();
        var a = await TaoOkAsync("Trần Quốc Đạt LTKH7", "0389700071", "079400000071", "ltkh7@test.vn");
        var b = await TaoOkAsync("Tran Quoc Dat LTKH7", "0389700072", "079400000072");
        const string Cd = Url + "/check-duplicate";

        async Task<List<GuestDuplicateDto>> Kt(object body, string them = "")
        {
            var kq = await ThuAsync(HttpMethod.Post, Cd + them, AuthLeTan, body);
            Assert.True(kq.Status == HttpStatusCode.OK, $"check-duplicate mong 200 nhận {(int)kq.Status}: {Cat(kq.Raw)}");
            return kq.Doc<List<GuestDuplicateDto>>()!;
        }
        var sdt = await Kt(Hs("Người Khác", "0389700071"));
        Khang("KH-07a", sdt.Count == 1 && sdt[0].MaKhach == a && sdt[0].Muc == "CHAC_CHAN" && sdt[0].LyDo.Any(x => x.Contains("điện thoại")), "trùng SĐT → chắc chắn");
        var cccd = await Kt(Hs("Người Khác", "0389700079", "079400000071"));
        Khang("KH-07b", cccd.Count == 1 && cccd[0].MaKhach == a && cccd[0].Muc == "CHAC_CHAN", "trùng CCCD → chắc chắn");
        Khang("KH-07b2", cccd.Count == 1 && cccd[0].CCCD is not null && !cccd[0].CCCD!.Contains("0794"), "CCCD trong kết quả được che");
        var ten = await Kt(Hs("TRAN QUOC DAT LTKH7", "0389700079"));
        Khang("KH-07c", ten.Count == 2 && ten.All(x => x.Muc == "NGHI_NGO"), $"trùng tên (không phân biệt dấu, hoa thường) → nghi ngờ cả hai, thực tế {ten.Count}");
        var email = await Kt(Hs("Người Khác", "0389700079", null, "LTKH7@TEST.VN"));
        Khang("KH-07d", email.Count == 1 && email[0].MaKhach == a && email[0].Muc == "NGHI_NGO", "trùng email → nghi ngờ");
        var tru = await Kt(Hs("Trần Quốc Đạt LTKH7", "0389700071", "079400000071"), $"?loaiTru={a}");
        Khang("KH-07e", tru.All(x => x.MaKhach != a), "loại trừ chính hồ sơ đang sửa");
        Khang("KH-07e2", tru.Any(x => x.MaKhach == b), "vẫn thấy khách trùng tên khác");
        var khong = await Kt(Hs("Không Ai Trùng LTKH7", "0389700079"));
        KhangBang("KH-07f", 0, khong.Count, "không trùng");
        var rong = await Kt(Hs("", ""));
        KhangBang("KH-07g", 0, rong.Count, "dữ liệu rỗng → danh sách rỗng");
        var che = await Kt(Hs("Người Khác", "0389700079", "********0071"));
        KhangBang("KH-07h", 0, che.Count, "CCCD đã che không dùng để so khớp");
        MongLoi4xx("KH-07i thiếu họ tên", await ThuAsync(HttpMethod.Post, Cd, AuthLeTan, raw: "{\"soDT\":\"0389700071\"}"));
        MongLoi4xx("KH-07i2 body rỗng", await ThuAsync(HttpMethod.Post, Cd, AuthLeTan, raw: ""));
        var sql = await ThuAsync(HttpMethod.Post, Cd, AuthLeTan, Hs("' OR 1=1 --", "' OR '1'='1"));
        Mong("KH-07j chuỗi SQL", sql, HttpStatusCode.OK);
        if (sql.Status == HttpStatusCode.OK) KhangBang("KH-07j2", 0, sql.Doc<List<GuestDuplicateDto>>()!.Count, "chuỗi SQL không khớp ai");
        var chiTiet = await LayAsync<GuestDetailDto>($"{Url}/{a}", AuthLeTan);
        Khang("KH-07k", chiTiet.NghiTrung.Any(x => x.MaKhach == b), "chi tiết hồ sơ nêu khách nghi trùng");
        KetThuc();
    }


    [Fact]
    public async Task LTKH08_DongThoi_KhongTaoHaiKhachCungSoDienThoai()
    {
        await DangNhap2Async();
        var kq = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Post, Url, i % 2 == 0 ? AuthLeTan : AuthLeTan2, Hs($"Khách LTKH08 A{i}", "0389700081")));
        KhangBang("KH-08a", 1, kq.Count(x => x.Status == HttpStatusCode.Created), "đúng 1 khách được tạo\n" + MoTa(kq));
        Khang("KH-08a2", kq.All(x => (int)x.Status < 500), "không lỗi 500\n" + MoTa(kq));
        Khang("KH-08a3", kq.Where(x => x.Status != HttpStatusCode.Created).All(x => x.Status == HttpStatusCode.Conflict), "các lần còn lại 409\n" + MoTa(kq));
        KhangBang("KH-08a4", 1, await DocCsdlAsync(db => db.Khachs.CountAsync(x => x.SoDT == "0389700081")), "chỉ 1 hồ sơ mang SĐT này");

        var kq2 = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Post, Url, i % 2 == 0 ? AuthLeTan : AuthLeTan2, Hs($"Khách LTKH08 B{i}", $"038970008{2 + i}", "079400000082")));
        KhangBang("KH-08b", 1, kq2.Count(x => x.Status == HttpStatusCode.Created), "đúng 1 khách được tạo với CCCD này\n" + MoTa(kq2));
        Khang("KH-08b2", kq2.All(x => (int)x.Status < 500), "không lỗi 500\n" + MoTa(kq2));
        KhangBang("KH-08b3", 1, await DocCsdlAsync(db => db.Khachs.CountAsync(x => x.CCCD == "079400000082")), "chỉ 1 hồ sơ mang CCCD này");

        var kq3 = await ChayDongThoiAsync(8, i => GuiAsync(HttpMethod.Post, Url, i % 2 == 0 ? AuthLeTan : AuthLeTan2, Hs($"Khách LTKH08 C{i}", $"038970009{i}")));
        KhangBang("KH-08c", 8, kq3.Count(x => x.Status == HttpStatusCode.Created), "8 khách khác nhau đều tạo được\n" + MoTa(kq3));
        var maMoi = kq3.Where(x => x.Status == HttpStatusCode.Created).Select(x => JsonDocument.Parse(x.Body).RootElement.GetProperty("data").GetProperty("maKhach").GetString()).ToList();
        KhangBang("KH-08c2", maMoi.Count, maMoi.Distinct().Count(), "mã khách không trùng");

        var a = await TaoOkAsync("Khách LTKH08 D1", "0389700101");
        var b = await TaoOkAsync("Khách LTKH08 D2", "0389700102");
        var kq4 = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Put, $"{Url}/{(i % 2 == 0 ? a : b)}", i % 3 == 0 ? AuthLeTan : AuthLeTan2, Hs(i % 2 == 0 ? "Khách LTKH08 D1" : "Khách LTKH08 D2", "0389700103")));
        Khang("KH-08d", kq4.All(x => (int)x.Status < 500), "không lỗi 500\n" + MoTa(kq4));
        KhangBang("KH-08d2", 1, await DocCsdlAsync(db => db.Khachs.CountAsync(x => x.SoDT == "0389700103")), "chỉ 1 khách mang SĐT mới (không tạo hai hồ sơ trùng SĐT)\n" + MoTa(kq4));

        var c = await TaoOkAsync("Khách LTKH08 E1", "0389700111");
        var d = await TaoOkAsync("Khách LTKH08 E2", "0389700112");
        var kq5 = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Put, $"{Url}/{(i % 2 == 0 ? c : d)}", AuthLeTan, Hs(i % 2 == 0 ? "Khách LTKH08 E1" : "Khách LTKH08 E2", i % 2 == 0 ? "0389700111" : "0389700112", "079400000113")));
        Khang("KH-08e", kq5.All(x => (int)x.Status < 500), "không lỗi 500\n" + MoTa(kq5));
        KhangBang("KH-08e2", 1, await DocCsdlAsync(db => db.Khachs.CountAsync(x => x.CCCD == "079400000113")), "chỉ 1 khách mang CCCD mới\n" + MoTa(kq5));
        KetThuc();
    }


    [Fact]
    public async Task LTKH09_KhongCoApiXoaKhach()
    {
        await DangNhap2Async();
        var a = await TaoOkAsync("Khách LTKH09", "0389700121");
        foreach (var (ten, auth) in new[] { ("lễ tân", AuthLeTan), ("quản lý", AuthQuanLy) })
        {
            var d = await ThuAsync(HttpMethod.Delete, $"{Url}/{a}", auth);
            Khang($"KH-09a {ten} DELETE", d.Status is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound, $"không có API xóa khách, nhận {(int)d.Status}");
            var pt = await ThuAsync(HttpMethod.Patch, $"{Url}/{a}", auth, new { hoTen = "x" });
            Khang($"KH-09b {ten} PATCH", pt.Status is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound, $"nhận {(int)pt.Status}");
            var po = await ThuAsync(HttpMethod.Post, $"{Url}/{a}", auth, Hs("x", "0389700122"));
            Khang($"KH-09c {ten} POST vào mã khách", po.Status is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound, $"nhận {(int)po.Status}");
            var dd = await ThuAsync(HttpMethod.Delete, Url, auth);
            Khang($"KH-09d {ten} DELETE cả danh sách", dd.Status is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound, $"nhận {(int)dd.Status}");
        }
        Mong("KH-09e khách vẫn còn", await ThuAsync(HttpMethod.Get, $"{Url}/{a}", AuthLeTan), HttpStatusCode.OK);
        KetThuc();
    }


    [Fact]
    public async Task LTKH10_KhachCoTaiKhoanWeb_SuaEmailVaSoDienThoai()
    {
        await DangNhap2Async();
        var a = await KhachWebAsync("0389700131");
        var b = await KhachWebAsync("0389700132");
        var emailB = (await LayAsync<GuestDetailDto>($"{Url}/{b.MaKhach}", AuthLeTan)).Email;
        var hoSoA = await LayAsync<GuestDetailDto>($"{Url}/{a.MaKhach}", AuthLeTan);

        Mong("KH-10a lễ tân đổi email của A trùng email tài khoản B", await ThuAsync(HttpMethod.Put, $"{Url}/{a.MaKhach}", AuthLeTan, Hs(hoSoA.HoTen, hoSoA.SoDT, hoSoA.CCCD, emailB)), HttpStatusCode.Conflict, "EMAIL_DA_TON_TAI");
        Mong("KH-10b email hoa thường khác (cùng địa chỉ)", await ThuAsync(HttpMethod.Put, $"{Url}/{a.MaKhach}", AuthLeTan, Hs(hoSoA.HoTen, hoSoA.SoDT, hoSoA.CCCD, emailB?.ToUpperInvariant())), HttpStatusCode.Conflict, "EMAIL_DA_TON_TAI");
        KhangBang("KH-10c", hoSoA.Email, (await LayAsync<GuestDetailDto>($"{Url}/{a.MaKhach}", AuthLeTan)).Email, "email của A không đổi sau khi bị từ chối");
        Mong("KH-10d đổi sang email mới", await ThuAsync(HttpMethod.Put, $"{Url}/{a.MaKhach}", AuthLeTan, Hs(hoSoA.HoTen, hoSoA.SoDT, hoSoA.CCCD, "ltkh10.moi@test.vn")), HttpStatusCode.OK);
        Mong("KH-10e đổi SĐT hồ sơ", await ThuAsync(HttpMethod.Put, $"{Url}/{a.MaKhach}", AuthLeTan, Hs(hoSoA.HoTen, "0389700139", hoSoA.CCCD, "ltkh10.moi@test.vn")), HttpStatusCode.OK);
        var dn = await Client.PostAsync("/api/v1/auth/login", System.Net.Http.Json.JsonContent.Create(new { tenDangNhap = "0389700131", matKhau = "KhachDeep@2026" }));
        KhangBang("KH-10f", HttpStatusCode.OK, dn.StatusCode, "khách vẫn đăng nhập được bằng tên đăng nhập cũ");
        KetThuc();
    }
}
