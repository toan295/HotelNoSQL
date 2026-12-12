using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Guests;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerDeepGuestTests : ManagerDeepBase
{
    public ManagerDeepGuestTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private const string G = "/api/v1/guests";

    private Task<KetQua> TaoAsync(AuthenticationHeaderValue? auth, string? hoTen, string? soDT, string? cccd = null, string? email = null, string? diaChi = null)
        => ThuAsync(HttpMethod.Post, G, auth, new { hoTen, soDT, cccd, email, diaChi });

    private Task<KetQua> SuaAsync(string ma, string? hoTen, string? soDT, string? cccd = null, string? email = null, string? diaChi = null)
        => ThuAsync(HttpMethod.Put, $"{G}/{ma}", AuthQuanLy, new { hoTen, soDT, cccd, email, diaChi });

    private async Task<GuestDto> TaoOkAsync(string hoTen, string soDT, string? cccd = null, string? email = null, string? diaChi = null)
    {
        var kq = await TaoAsync(AuthQuanLy, hoTen, soDT, cccd, email, diaChi);
        Assert.True(kq.Status == HttpStatusCode.Created, $"setup tạo khách {soDT}: {(int)kq.Status} {kq.Raw}");
        return kq.Doc<GuestDto>()!;
    }

    private async Task<List<JsonElement>> TimAsync(string query)
    {
        var kq = await ThuAsync(HttpMethod.Get, $"{G}?{query}", AuthQuanLy);
        Assert.Equal(HttpStatusCode.OK, kq.Status);
        return kq.Data().EnumerateArray().ToList();
    }

    private static List<string> Ma(IEnumerable<JsonElement> ds) => ds.Select(x => x.GetProperty("maKhach").GetString()!).ToList();



    [Fact]
    public async Task KH02_TaoDung_DuLieuDuocChuanHoaVaGhiNhatKy()
    {
        await DangNhapCacVaiTroAsync();
        var kq = Mong("KH-02 tạo đủ trường", await TaoAsync(AuthQuanLy, "  Nguyễn Zeph Hạnh  ", " 0395100010 ", " 079510000010 ", "  Hanh.Zeph@Example.com ", "  12 Lê Lợi, Quận 1  "), HttpStatusCode.Created);
        var g = kq.Doc<GuestDto>()!;
        Khang("KH-02 mã", g.MaKhach.StartsWith("KH"), $"mã khách '{g.MaKhach}' phải bắt đầu KH");
        KhangBang("KH-02 họ tên cắt khoảng trắng", "Nguyễn Zeph Hạnh", g.HoTen);
        KhangBang("KH-02 SĐT cắt khoảng trắng", "0395100010", g.SoDT);
        KhangBang("KH-02 CCCD cắt khoảng trắng", "079510000010", g.CCCD);
        KhangBang("KH-02 email cắt khoảng trắng", "Hanh.Zeph@Example.com", g.Email);
        KhangBang("KH-02 địa chỉ cắt khoảng trắng", "12 Lê Lợi, Quận 1", g.DiaChi);

        var toiThieu = Mong("KH-02 tạo tối thiểu (tên + SĐT)", await TaoAsync(AuthQuanLy, "Zeph Tối Thiểu", "0395100011"), HttpStatusCode.Created).Doc<GuestDto>()!;
        Khang("KH-02 tối thiểu: CCCD/email/địa chỉ rỗng", toiThieu.CCCD is null && toiThieu.Email is null, "CCCD và email phải null khi không nhập");
        var rong = Mong("KH-02 tạo với CCCD/email rỗng", await TaoAsync(AuthQuanLy, "Zeph Chuỗi Rỗng", "0395100012", "", ""), HttpStatusCode.Created).Doc<GuestDto>()!;
        Khang("KH-02 chuỗi rỗng → null", rong.CCCD is null && rong.Email is null, $"CCCD='{rong.CCCD}' email='{rong.Email}' phải là null");
        Mong("KH-02 họ tên 100 ký tự", await TaoAsync(AuthQuanLy, new string('Z', 100), "0395100013"), HttpStatusCode.Created);
        Mong("KH-02 địa chỉ 255 ký tự", await TaoAsync(AuthQuanLy, "Zeph Địa Chỉ Dài", "0395100014", diaChi: new string('d', 255)), HttpStatusCode.Created);
        Mong("KH-02 CCCD 6 ký tự", await TaoAsync(AuthQuanLy, "Zeph CCCD Ngắn", "0395100015", "795100"), HttpStatusCode.Created);
        Mong("KH-02 CCCD 20 ký tự", await TaoAsync(AuthQuanLy, "Zeph CCCD Dài", "0395100016", "07951000001600000016"), HttpStatusCode.Created);
        Mong("KH-02 hộ chiếu chữ+số", await TaoAsync(AuthQuanLy, "Zeph Hộ Chiếu", "0395100017", "B7951000017"), HttpStatusCode.Created);
        Mong("KH-02 SĐT 9 số", await TaoAsync(AuthQuanLy, "Zeph SĐT 9", "395100018"), HttpStatusCode.Created);
        Mong("KH-02 SĐT 15 số", await TaoAsync(AuthQuanLy, "Zeph SĐT 15", "039510001900019"), HttpStatusCode.Created);

        var chiTiet = Mong("KH-02 chi tiết", await ThuAsync(HttpMethod.Get, $"{G}/{g.MaKhach}", AuthQuanLy), HttpStatusCode.OK).Doc<GuestDetailDto>()!;
        KhangBang("KH-02 chi tiết hiện đủ CCCD", "079510000010", chiTiet.CCCD);
        Khang("KH-02 chi tiết có lịch sử hồ sơ TAO_KHACH", chiTiet.LichSuHoSo.Any(x => x.HanhDong.Contains("Tạo") || x.HanhDong.Contains("TAO")), $"lịch sử hồ sơ: {string.Join("|", chiTiet.LichSuHoSo.Select(x => x.HanhDong))}");
        Khang("KH-02 lịch sử hồ sơ KHÔNG lộ CCCD đầy đủ", chiTiet.LichSuHoSo.All(x => x.ChiTiet is null || !x.ChiTiet.Contains("079510000010")), "nhật ký chứa CCCD đầy đủ");
        var ds = await TimAsync($"q={g.MaKhach}");
        var dong = ds.SingleOrDefault(x => x.GetProperty("maKhach").GetString() == g.MaKhach);
        KhangBang("KH-02 danh sách che CCCD (4 ký tự cuối)", "********0010", dong.ValueKind == JsonValueKind.Undefined ? null : dong.GetProperty("cccd").GetString());
        var nk = await NhatKyAsync($"q={g.MaKhach}");
        Khang("KH-02 nhật ký TAO_KHACH", nk.Any(x => x.HanhDong == "TAO_KHACH"), "không có dòng nhật ký TAO_KHACH");
        Khang("KH-02 nhật ký không lộ CCCD", nk.All(x => x.ChiTiet is null || !x.ChiTiet.Contains("079510000010")), "nhật ký lộ CCCD đầy đủ");
        KhangBang("KH-02 chưa ở lần nào", 0, chiTiet.SoLuotO);
        KhangBang("KH-02 loại khách cá nhân", "CA_NHAN", chiTiet.LoaiKhach);
        KetThuc();
    }


    [Fact]
    public async Task KH03_DuLieuSai_BaoDungLoi()
    {
        await DangNhapCacVaiTroAsync();
        var truoc = (await ThuAsync(HttpMethod.Get, $"{G}?pageSize=1", AuthQuanLy)).Json().GetProperty("meta").GetProperty("totalItems").GetInt32();

        Mong("KH-03a họ tên null", await TaoAsync(AuthQuanLy, null, "0395100020"), HttpStatusCode.BadRequest);
        Mong("KH-03a họ tên rỗng", await TaoAsync(AuthQuanLy, "", "0395100020"), HttpStatusCode.BadRequest, "THIEU_HO_TEN");
        Mong("KH-03a họ tên toàn dấu cách", await TaoAsync(AuthQuanLy, "     ", "0395100020"), HttpStatusCode.BadRequest, "THIEU_HO_TEN");
        Mong("KH-03a họ tên 101 ký tự", await TaoAsync(AuthQuanLy, new string('A', 101), "0395100020"), HttpStatusCode.BadRequest);
        MongLoi4xx("KH-03a họ tên 1 ký tự (đề xuất: tối thiểu 2)", await TaoAsync(AuthQuanLy, "A", "0395100020"));
        MongLoi4xx("KH-03a họ tên chỉ là số '12345' (đề xuất: phải có chữ)", await TaoAsync(AuthQuanLy, "12345", "0395100021"));
        Mong("KH-03b SĐT null", await TaoAsync(AuthQuanLy, "Zeph Sai", null), HttpStatusCode.BadRequest);
        Mong("KH-03b SĐT rỗng", await TaoAsync(AuthQuanLy, "Zeph Sai", ""), HttpStatusCode.BadRequest, "THIEU_SO_DIEN_THOAI");
        Mong("KH-03b SĐT chữ", await TaoAsync(AuthQuanLy, "Zeph Sai", "abcdefghij"), HttpStatusCode.BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE");
        Mong("KH-03b SĐT 8 số", await TaoAsync(AuthQuanLy, "Zeph Sai", "39510002"), HttpStatusCode.BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE");
        Mong("KH-03b SĐT 16 số", await TaoAsync(AuthQuanLy, "Zeph Sai", "0395100020123456"), HttpStatusCode.BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE");
        Mong("KH-03b SĐT có dấu cách giữa", await TaoAsync(AuthQuanLy, "Zeph Sai", "0395 100 022"), HttpStatusCode.BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE");
        Mong("KH-03b SĐT có +84", await TaoAsync(AuthQuanLy, "Zeph Sai", "+84395100023"), HttpStatusCode.BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE");
        Mong("KH-03b SĐT có dấu gạch", await TaoAsync(AuthQuanLy, "Zeph Sai", "0395-100-024"), HttpStatusCode.BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE");
        Mong("KH-03b SĐT chữ số Ả Rập mở rộng", await TaoAsync(AuthQuanLy, "Zeph Sai", "٠٣٩٥١٠٠٠٢٥"), HttpStatusCode.BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE");
        MongLoi4xx("KH-03b SĐT 9 số toàn số 0 (đề xuất: không phải số điện thoại)", await TaoAsync(AuthQuanLy, "Zeph Sai", "000000000"));
        foreach (var email in new[] { "abc", "a@b", "a@b.", "@b.com", "a b@c.com", "a@@b.com", new string('a', 97) + "@b.co" })
            Mong($"KH-03c email '{Cat(email, 20)}'", await TaoAsync(AuthQuanLy, "Zeph Sai", "0395100026", email: email), HttpStatusCode.BadRequest, "EMAIL_KHONG_HOP_LE");
        foreach (var cccd in new[] { "12345", "1234567890123456789012", "0795 1000 0027", "07951-00027", "079510*0027", "********0010", "0795100027!" })
            MongLoi4xx($"KH-03d CCCD '{cccd}'", await TaoAsync(AuthQuanLy, "Zeph Sai", "0395100027", cccd));
        Mong("KH-03d CCCD đã che từ danh sách báo mã riêng", await TaoAsync(AuthQuanLy, "Zeph Sai", "0395100027", "********0010"), HttpStatusCode.BadRequest, "CCCD_KHONG_HOP_LE");
        Mong("KH-03e địa chỉ 256 ký tự", await TaoAsync(AuthQuanLy, "Zeph Sai", "0395100028", diaChi: new string('d', 256)), HttpStatusCode.BadRequest);
        Mong("KH-03f body rỗng", await ThuAsync(HttpMethod.Post, G, AuthQuanLy, raw: ""), HttpStatusCode.BadRequest);
        Mong("KH-03f JSON hỏng", await ThuAsync(HttpMethod.Post, G, AuthQuanLy, raw: "{hoTen:"), HttpStatusCode.BadRequest);
        Mong("KH-03f JSON mảng thay vì object", await ThuAsync(HttpMethod.Post, G, AuthQuanLy, raw: "[1,2]"), HttpStatusCode.BadRequest);
        Mong("KH-03f kiểu dữ liệu sai (họ tên là số)", await ThuAsync(HttpMethod.Post, G, AuthQuanLy, raw: "{\"hoTen\":123,\"soDT\":\"0395100029\"}"), HttpStatusCode.BadRequest);
        Mong("KH-03f SĐT là số JSON", await ThuAsync(HttpMethod.Post, G, AuthQuanLy, raw: "{\"hoTen\":\"Zeph Số\",\"soDT\":395100029}"), HttpStatusCode.BadRequest);
        Mong("KH-03f object rỗng", await ThuAsync(HttpMethod.Post, G, AuthQuanLy, raw: "{}"), HttpStatusCode.BadRequest);

        var sau = (await ThuAsync(HttpMethod.Get, $"{G}?pageSize=1", AuthQuanLy)).Json().GetProperty("meta").GetProperty("totalItems").GetInt32();
        Khang("KH-03 không tạo ngầm hồ sơ khi báo lỗi", sau - truoc <= 3, $"số khách tăng {sau - truoc} dù hầu hết yêu cầu bị từ chối");

        var g = await TaoOkAsync("Zeph Sửa Sai", "0395100030", "079510000030");
        Mong("KH-03g sửa họ tên rỗng", await SuaAsync(g.MaKhach, "", g.SoDT, g.CCCD), HttpStatusCode.BadRequest, "THIEU_HO_TEN");
        Mong("KH-03g sửa SĐT sai", await SuaAsync(g.MaKhach, g.HoTen, "12ab", g.CCCD), HttpStatusCode.BadRequest, "SO_DIEN_THOAI_KHONG_HOP_LE");
        Mong("KH-03g sửa email sai", await SuaAsync(g.MaKhach, g.HoTen, g.SoDT, g.CCCD, "khong-phai-email"), HttpStatusCode.BadRequest, "EMAIL_KHONG_HOP_LE");
        Mong("KH-03g sửa CCCD đã che", await SuaAsync(g.MaKhach, g.HoTen, g.SoDT, "********0030"), HttpStatusCode.BadRequest, "CCCD_KHONG_HOP_LE");
        Mong("KH-03g sửa mã không tồn tại", await SuaAsync("KH999999", g.HoTen, g.SoDT, g.CCCD), HttpStatusCode.NotFound, "KHONG_TIM_THAY_KHACH_HANG");
        Mong("KH-03g xem mã không tồn tại", await ThuAsync(HttpMethod.Get, $"{G}/KH999999", AuthQuanLy), HttpStatusCode.NotFound, "KHONG_TIM_THAY_KHACH_HANG");
        var sauSua = Mong("KH-03g hồ sơ không đổi sau các lần sửa lỗi", await ThuAsync(HttpMethod.Get, $"{G}/{g.MaKhach}", AuthQuanLy), HttpStatusCode.OK).Doc<GuestDetailDto>()!;
        KhangBang("KH-03g họ tên giữ nguyên", g.HoTen, sauSua.HoTen);
        KhangBang("KH-03g SĐT giữ nguyên", g.SoDT, sauSua.SoDT);
        KetThuc();
    }


    [Fact]
    public async Task KH04_TrungLap_VaKiemTraTrung()
    {
        await DangNhapCacVaiTroAsync();
        var a = await TaoOkAsync("Lê Zeph Trùng", "0395100040", "079510000040", "trung.zeph@example.com");

        Mong("KH-04 trùng SĐT", await TaoAsync(AuthQuanLy, "Người Khác Zeph", "0395100040"), HttpStatusCode.Conflict, "SDT_DA_TON_TAI");
        Mong("KH-04 trùng CCCD", await TaoAsync(AuthQuanLy, "Người Khác Zeph", "0395100041", "079510000040"), HttpStatusCode.Conflict, "CCCD_DA_TON_TAI");
        Mong("KH-04 trùng SĐT có dấu cách hai đầu", await TaoAsync(AuthQuanLy, "Người Khác Zeph", " 0395100040 "), HttpStatusCode.Conflict, "SDT_DA_TON_TAI");
        Mong("KH-04 trùng CCCD khác hoa/thường", await TaoAsync(AuthQuanLy, "Người Khác Zeph", "0395100042", "B7951000042"), HttpStatusCode.Created);
        Mong("KH-04 trùng CCCD hoa/thường (b…)", await TaoAsync(AuthQuanLy, "Người Khác Zeph", "0395100043", "b7951000042"), HttpStatusCode.Conflict, "CCCD_DA_TON_TAI");
        Mong("KH-04 trùng họ tên + email vẫn tạo được (người khác SĐT/CCCD)", await TaoAsync(AuthQuanLy, "Lê Zeph Trùng", "0395100044", "079510000044", "trung.zeph@example.com"), HttpStatusCode.Created);

        var kt = Mong("KH-04 check-duplicate theo SĐT", await ThuAsync(HttpMethod.Post, $"{G}/check-duplicate", AuthQuanLy, new { hoTen = "Ai Đó", soDT = "0395100040" }), HttpStatusCode.OK);
        var ds = kt.Data().EnumerateArray().ToList();
        Khang("KH-04 check SĐT: báo CHAC_CHAN", ds.Any(x => x.GetProperty("maKhach").GetString() == a.MaKhach && x.GetProperty("muc").GetString() == "CHAC_CHAN"), kt.Raw);
        Khang("KH-04 check: không lộ CCCD đầy đủ", !kt.Raw.Contains("079510000040"), "check-duplicate trả CCCD đầy đủ");

        var theoTen = (await ThuAsync(HttpMethod.Post, $"{G}/check-duplicate", AuthQuanLy, new { hoTen = "LE ZEPH TRUNG", soDT = "0395100050" })).Data().EnumerateArray().ToList();
        Khang("KH-04 check họ tên không dấu, hoa/thường → NGHI_NGO", theoTen.Any(x => x.GetProperty("muc").GetString() == "NGHI_NGO" && x.GetProperty("maKhach").GetString() == a.MaKhach), JsonSerializer.Serialize(theoTen));
        var theoEmail = (await ThuAsync(HttpMethod.Post, $"{G}/check-duplicate", AuthQuanLy, new { hoTen = "Khác Hẳn", soDT = "0395100051", email = "TRUNG.ZEPH@EXAMPLE.COM" })).Data().EnumerateArray().ToList();
        Khang("KH-04 check email hoa/thường → NGHI_NGO", theoEmail.Any(x => x.GetProperty("maKhach").GetString() == a.MaKhach), JsonSerializer.Serialize(theoEmail));
        var theoCccd = (await ThuAsync(HttpMethod.Post, $"{G}/check-duplicate", AuthQuanLy, new { hoTen = "Khác Hẳn", soDT = "0395100052", cccd = "079510000040" })).Data().EnumerateArray().ToList();
        Khang("KH-04 check CCCD → CHAC_CHAN", theoCccd.Any(x => x.GetProperty("maKhach").GetString() == a.MaKhach && x.GetProperty("muc").GetString() == "CHAC_CHAN"), JsonSerializer.Serialize(theoCccd));
        var loaiTru = (await ThuAsync(HttpMethod.Post, $"{G}/check-duplicate?loaiTru={a.MaKhach}", AuthQuanLy, new { hoTen = a.HoTen, soDT = a.SoDT, cccd = a.CCCD })).Data().EnumerateArray().ToList();
        Khang("KH-04 loaiTru bỏ chính hồ sơ đang sửa", loaiTru.All(x => x.GetProperty("maKhach").GetString() != a.MaKhach), JsonSerializer.Serialize(loaiTru));
        var rong = await ThuAsync(HttpMethod.Post, $"{G}/check-duplicate", AuthQuanLy, new { });
        Khang("KH-04 check rỗng → 400 hoặc danh sách rỗng, không lỗi 500", rong.Status == HttpStatusCode.BadRequest || (rong.Status == HttpStatusCode.OK && rong.Data().GetArrayLength() == 0), rong.Raw);
        var daChe = (await ThuAsync(HttpMethod.Post, $"{G}/check-duplicate", AuthQuanLy, new { hoTen = "Khác Hẳn Zeph", soDT = "0395100053", cccd = "********0040" })).Data().EnumerateArray().ToList();
        Khang("KH-04 check CCCD đã che bị bỏ qua (không khớp bừa)", daChe.Count == 0, JsonSerializer.Serialize(daChe));
        var ky = (await ThuAsync(HttpMethod.Post, $"{G}/check-duplicate", AuthQuanLy, new { hoTen = "%", soDT = "_" }));
        Khang("KH-04 check ký tự đặc biệt không lỗi 500", (int)ky.Status < 500, ky.Raw);

        var b = await TaoOkAsync("Phạm Zeph Hai", "0395100045", "079510000045");
        Mong("KH-04 sửa sang SĐT của người khác", await SuaAsync(b.MaKhach, b.HoTen, "0395100040", b.CCCD), HttpStatusCode.Conflict, "SDT_DA_TON_TAI");
        Mong("KH-04 sửa sang CCCD của người khác", await SuaAsync(b.MaKhach, b.HoTen, b.SoDT, "079510000040"), HttpStatusCode.Conflict, "CCCD_DA_TON_TAI");
        Mong("KH-04 sửa giữ nguyên SĐT/CCCD của chính mình", await SuaAsync(b.MaKhach, "Phạm Zeph Hai Sửa", b.SoDT, b.CCCD), HttpStatusCode.OK);
        KetThuc();
    }


    [Fact]
    public async Task KH05_TimKiem_PhanTrang_BoLoc()
    {
        await DangNhapCacVaiTroAsync();
        var a = await TaoOkAsync("Đặng Văn Quyenzx", "0395100060", "079510000060", "dang.quyenzx@mail.vn");
        var b = await TaoOkAsync("đặng thị quyenzx", "0395100061", "079510000061");
        var c = await TaoOkAsync("Công ty TNHH Quyenzx", "0395100062", "079510000062");
        var d = await TaoOkAsync("Ngô Bảo Châu", "0395100063", "079510000063");

        async Task Co(string kb, string q, bool phaiCo, params GuestDto[] khach)
        {
            var ma = Ma(await TimAsync($"pageSize=100&q={Uri.EscapeDataString(q)}"));
            foreach (var k in khach)
                if (ma.Contains(k.MaKhach) != phaiCo) Loi.Add($"[KH-05 {kb}] q='{q}' {(phaiCo ? "phải có" : "không được có")} {k.HoTen}; kết quả: {string.Join(",", ma.Take(10))}");
        }
        await Co("tên có dấu", "Đặng Văn", true, a);
        await Co("tên không dấu", "dang van", true, a);
        await Co("không phân biệt hoa thường", "DANG VAN QUYENZX", true, a);
        await Co("tên viết thường có dấu thanh khác", "đặng", true, a, b);
        await Co("nhiều từ phải khớp tất cả", "dang quyenzx", true, a, b);
        await Co("nhiều từ không khớp hết", "dang quyenzx ngo", false, a, b);
        await Co("thứ tự từ bất kỳ", "quyenzx dang", true, a, b);
        await Co("theo SĐT đầy đủ", "0395100060", true, a);
        await Co("theo SĐT một phần", "39510006", true, a, b, c, d);
        await Co("theo CCCD đầy đủ", "079510000062", true, c);
        await Co("theo 4 số cuối CCCD (đúng thứ nhân viên nhìn thấy trên danh sách)", "0063", true, d);
        await Co("theo email", "dang.quyenzx@mail", true, a);
        await Co("theo mã khách", a.MaKhach, true, a);
        await Co("khoảng trắng thừa hai đầu", "   quyenzx   ", true, a, b, c);
        await Co("không có kết quả", "zzzkhongco999", false, a, b, c, d);
        foreach (var dac in new[] { "%", "_", "'", "\"", "[", "]", "[a-z]", "\\", ";--", "' OR 1=1 --", "<script>", "%%%", "\0", "😀" })
        {
            var kq = await ThuAsync(HttpMethod.Get, $"{G}?pageSize=100&q={Uri.EscapeDataString(dac)}", AuthQuanLy);
            Khang($"KH-05 ký tự đặc biệt '{Cat(dac, 12)}' không lỗi 500", (int)kq.Status < 500, kq.Raw);
            if (kq.Status == HttpStatusCode.OK && dac is "%" or "_" or "[a-z]" or "%%%")
            {
                var soKetQua = kq.Data().GetArrayLength();
                var tong = (await ThuAsync(HttpMethod.Get, $"{G}?pageSize=1", AuthQuanLy)).Json().GetProperty("meta").GetProperty("totalItems").GetInt32();
                Khang($"KH-05 ký tự đại diện '{dac}' phải tìm đúng ký tự đó, không khớp mọi khách", soKetQua < Math.Min(tong, 100) || tong <= 1, $"trả {soKetQua}/{tong} khách");
            }
        }
        var qDai = await ThuAsync(HttpMethod.Get, $"{G}?q={new string('a', 5000)}", AuthQuanLy);
        Khang("KH-05 từ khóa 5000 ký tự không lỗi 500", (int)qDai.Status < 500, Cat(qDai.Raw));
        var qNhieuTu = await ThuAsync(HttpMethod.Get, $"{G}?q={string.Join("+", Enumerable.Range(0, 50).Select(i => "a" + i))}", AuthQuanLy);
        Khang("KH-05 50 từ khóa không lỗi 500", (int)qNhieuTu.Status < 500, Cat(qNhieuTu.Raw));

        var tatCa = await ThuAsync(HttpMethod.Get, $"{G}?pageSize=100&q=quyenzx", AuthQuanLy);
        var meta = tatCa.Json().GetProperty("meta");
        KhangBang("KH-05 tổng khớp 3 khách", 3, meta.GetProperty("totalItems").GetInt32());
        var p1 = await ThuAsync(HttpMethod.Get, $"{G}?pageSize=2&page=1&q=quyenzx", AuthQuanLy);
        var p2 = await ThuAsync(HttpMethod.Get, $"{G}?pageSize=2&page=2&q=quyenzx", AuthQuanLy);
        var p3 = await ThuAsync(HttpMethod.Get, $"{G}?pageSize=2&page=3&q=quyenzx", AuthQuanLy);
        KhangBang("KH-05 trang 1 có 2", 2, p1.Data().GetArrayLength());
        KhangBang("KH-05 trang 2 có 1", 1, p2.Data().GetArrayLength());
        KhangBang("KH-05 trang 3 trống", 0, p3.Data().GetArrayLength());
        KhangBang("KH-05 tổng số trang", 2, p1.Json().GetProperty("meta").GetProperty("totalPages").GetInt32());
        var hop = Ma(p1.Data().EnumerateArray().Concat(p2.Data().EnumerateArray()));
        KhangBang("KH-05 các trang không trùng/không sót", 3, hop.Distinct().Count());
        KhangBang("KH-05 pageSize=0 → ép về 1", 1, (await ThuAsync(HttpMethod.Get, $"{G}?pageSize=0&q=quyenzx", AuthQuanLy)).Data().GetArrayLength());
        KhangBang("KH-05 pageSize=-5 → ép về 1", 1, (await ThuAsync(HttpMethod.Get, $"{G}?pageSize=-5&q=quyenzx", AuthQuanLy)).Data().GetArrayLength());
        Khang("KH-05 pageSize=100000 → tối đa 100", (await ThuAsync(HttpMethod.Get, $"{G}?pageSize=100000", AuthQuanLy)).Data().GetArrayLength() <= 100, "trả quá 100 dòng");
        KhangBang("KH-05 page=0 → trang 1", 3, (await ThuAsync(HttpMethod.Get, $"{G}?page=0&pageSize=50&q=quyenzx", AuthQuanLy)).Data().GetArrayLength());
        KhangBang("KH-05 page=-3 → trang 1", 3, (await ThuAsync(HttpMethod.Get, $"{G}?page=-3&pageSize=50&q=quyenzx", AuthQuanLy)).Data().GetArrayLength());
        Mong("KH-05 page quá lớn", await ThuAsync(HttpMethod.Get, $"{G}?page=2147483647&pageSize=100&q=quyenzx", AuthQuanLy), HttpStatusCode.OK);
        Mong("KH-05 page không phải số", await ThuAsync(HttpMethod.Get, $"{G}?page=abc", AuthQuanLy), HttpStatusCode.BadRequest);

        var theoTen = Ma(await TimAsync("pageSize=100&q=quyenzx&sapXep=ten"));
        KhangBang("KH-05 sắp theo tên: 'Công ty' trước 'đặng'", c.MaKhach, theoTen.FirstOrDefault());
        var moi = Ma(await TimAsync("pageSize=100&q=quyenzx&sapXep=moi"));
        KhangBang("KH-05 sắp mới nhất trước", c.MaKhach, moi.FirstOrDefault());
        var macDinh = Ma(await TimAsync("pageSize=100&q=quyenzx"));
        KhangBang("KH-05 mặc định theo mã tăng dần", a.MaKhach, macDinh.FirstOrDefault());
        Mong("KH-05 sapXep lạ không lỗi", await ThuAsync(HttpMethod.Get, $"{G}?sapXep=xyz", AuthQuanLy), HttpStatusCode.OK);

        var dn = Ma(await TimAsync("pageSize=100&loc=doanh_nghiep&q=quyenzx"));
        Khang("KH-05 lọc doanh nghiệp có 'Công ty'", dn.Contains(c.MaKhach) && !dn.Contains(a.MaKhach), string.Join(",", dn));
        KhangBang("KH-05 loại khách 'Công ty' = DOANH_NGHIEP", "DOANH_NGHIEP", (await TimAsync("q=" + c.MaKhach)).Single().GetProperty("loaiKhach").GetString());
        KhangBang("KH-05 loại khách cá nhân", "CA_NHAN", (await TimAsync("q=" + a.MaKhach)).Single().GetProperty("loaiKhach").GetString());
        var khachTk = await TaoKhachDangNhapAsync("0395100064");
        var coTk = Ma(await TimAsync("pageSize=100&loc=co_tai_khoan&q=0395100064"));
        Khang("KH-05 lọc có tài khoản", coTk.Count == 1, string.Join(",", coTk));
        var khongTk = Ma(await TimAsync("pageSize=100&loc=co_tai_khoan&q=quyenzx"));
        KhangBang("KH-05 lọc có tài khoản không lẫn khách chưa có TK", 0, khongTk.Count);
        MongLoi4xx("KH-05 bộ lọc không hợp lệ 'loc=abc' (đề xuất: báo lỗi thay vì bỏ qua âm thầm)", await ThuAsync(HttpMethod.Get, $"{G}?loc=abc", AuthQuanLy));
        KetThuc();
    }


    [Fact]
    public async Task KH06_ChiTiet_LichSuLuuTru_ThongKe_CongNo()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("D2 KH Lưu trú", 500_000m, "D2K01", "D2K02", "D2K03");
        var g = await TaoOkAsync("Vũ Zeph Lưu Trú", "0395100070", "079510000070");
        var h = await TaoOkAsync("Vũ Zeph Lưu Trú", "0395100071", "079510000071");

        var huy = await TaoPhieuDatAsync(AuthLeTan, g.MaKhach, maLoai, 1, HomNay.AddDays(40), HomNay.AddDays(41));
        await HuyPhieuAsync(huy.MaPhieuDat);
        var phieuB = await TaoPhieuDatDaXacNhanAsync(AuthLeTan, g.MaKhach, maLoai, 1);
        var maHD = await NhanVaTraPhongTheoPhieuAsync(phieuB.MaPhieuDat, phongs[0]);
        var vangLai = await NhanPhongWalkInAsync(AuthLeTan, g.MaKhach, phongs[1], 1);
        var phieuH = await TaoPhieuDatAsync(AuthLeTan, h.MaKhach, maLoai, 1, HomNay.AddDays(50), HomNay.AddDays(51));

        var hd = await HoaDonAsync(maHD);
        var ct = Mong("KH-06 chi tiết G", await ThuAsync(HttpMethod.Get, $"{G}/{g.MaKhach}", AuthQuanLy), HttpStatusCode.OK).Doc<GuestDetailDto>()!;
        KhangBang("KH-06 số lượt hủy", 1, ct.SoLuotHuy);
        KhangBang("KH-06 số lượt ở (không tính phiếu hủy)", 2, ct.SoLuotO);
        Khang("KH-06 đang ở", ct.DangO, "khách đang có lượt vãng lai nhưng DangO=false");
        KhangBang("KH-06 tổng chi tiêu = hóa đơn đã lập (tổng + cọc đã trừ)", hd.TongTien + hd.TienDaCoc, ct.TongChiTieu);
        KhangBang("KH-06 còn nợ = nợ hóa đơn", hd.ConNo, ct.ConNo);
        KhangBang("KH-06 lịch sử có đúng 3 lượt (hủy + đã trả + vãng lai)", 3, ct.LichSuLuuTru.Count);
        Khang("KH-06 lịch sử không chứa phiếu của người trùng tên", ct.LichSuLuuTru.All(x => x.MaPhieuDat != phieuH.MaPhieuDat), "lẫn phiếu của khách cùng họ tên");
        var dongHuy = ct.LichSuLuuTru.SingleOrDefault(x => x.MaPhieuDat == huy.MaPhieuDat);
        KhangBang("KH-06 phiếu hủy hiển thị DA_HUY", "DA_HUY", dongHuy?.TrangThai);
        var dongB = ct.LichSuLuuTru.SingleOrDefault(x => x.MaPhieuDat == phieuB.MaPhieuDat);
        KhangBang("KH-06 phiếu đã nhận-trả: mã hóa đơn", maHD, dongB?.MaHoaDon);
        KhangBang("KH-06 phiếu đã nhận-trả: phòng", phongs[0], dongB?.DanhSachPhong);
        KhangBang("KH-06 phiếu đã nhận-trả: còn nợ", hd.ConNo, dongB?.ConNo ?? -1);
        var dongVl = ct.LichSuLuuTru.SingleOrDefault(x => x.MaPhieuNhan == vangLai.MaPhieuNhan);
        KhangBang("KH-06 lượt vãng lai: loại", "VANG_LAI", dongVl?.LoaiLuuTru);
        KhangBang("KH-06 lượt vãng lai: đang ở", "DANG_O", dongVl?.TrangThai);
        KhangBang("KH-06 lượt vãng lai: phòng", phongs[1], dongVl?.DanhSachPhong);
        Khang("KH-06 sắp lịch sử mới nhất trước", ct.LichSuLuuTru.Zip(ct.LichSuLuuTru.Skip(1)).All(p => p.First.NgayDonDuKien >= p.Second.NgayDonDuKien), "thứ tự lịch sử sai");
        Khang("KH-06 người trùng họ tên được cảnh báo NGHI_NGO", ct.NghiTrung.Any(x => x.MaKhach == h.MaKhach && x.Muc == "NGHI_NGO"), JsonSerializer.Serialize(ct.NghiTrung));

        var dong = (await TimAsync($"q={g.MaKhach}")).Single();
        KhangBang("KH-06 danh sách: số lượt ở", 2, dong.GetProperty("soLuotO").GetInt32());
        Khang("KH-06 danh sách: đang ở", dong.GetProperty("dangO").GetBoolean(), "dangO=false");
        Khang("KH-06 lọc dang_o có G", Ma(await TimAsync("pageSize=100&loc=dang_o&q=Zeph")).Contains(g.MaKhach), "thiếu G");
        Khang("KH-06 lọc dang_o không có H", !Ma(await TimAsync("pageSize=100&loc=dang_o&q=Zeph")).Contains(h.MaKhach), "có H");
        Khang("KH-06 lọc con_no có G", Ma(await TimAsync("pageSize=100&loc=con_no&q=Zeph")).Contains(g.MaKhach), "thiếu G");
        Khang("KH-06 lọc con_no không có H", !Ma(await TimAsync("pageSize=100&loc=con_no&q=Zeph")).Contains(h.MaKhach), "có H");

        await ThuTienMatAsync(maHD, hd.ConNo);
        var sau = Mong("KH-06 chi tiết sau khi thu đủ", await ThuAsync(HttpMethod.Get, $"{G}/{g.MaKhach}", AuthQuanLy), HttpStatusCode.OK).Doc<GuestDetailDto>()!;
        KhangBang("KH-06 hết nợ", 0m, sau.ConNo);
        Khang("KH-06 lọc con_no không còn G", !Ma(await TimAsync("pageSize=100&loc=con_no&q=Zeph")).Contains(g.MaKhach), "G vẫn bị coi là còn nợ");
        KhangBang("KH-06 tổng chi tiêu không đổi sau thu", hd.TongTien + hd.TienDaCoc, sau.TongChiTieu);

        Mong("KH-06 sửa hồ sơ", await SuaAsync(g.MaKhach, "Vũ Zeph Lưu Trú Mới", g.SoDT, "079510000072", "moi.zeph@example.com", "Hà Nội"), HttpStatusCode.OK);
        var sua = Mong("KH-06 chi tiết sau sửa", await ThuAsync(HttpMethod.Get, $"{G}/{g.MaKhach}", AuthQuanLy), HttpStatusCode.OK).Doc<GuestDetailDto>()!;
        var dongSua = sua.LichSuHoSo.FirstOrDefault(x => x.ChiTiet is not null && x.ChiTiet.Contains("hoTen"));
        Khang("KH-06 lịch sử hồ sơ ghi hoTen cũ → mới", dongSua is not null && dongSua.ChiTiet!.Contains("Vũ Zeph Lưu Trú") && dongSua.ChiTiet.Contains("Mới"), JsonSerializer.Serialize(sua.LichSuHoSo));
        Khang("KH-06 lịch sử hồ sơ không lộ CCCD", sua.LichSuHoSo.All(x => x.ChiTiet is null || (!x.ChiTiet.Contains("079510000070") && !x.ChiTiet.Contains("079510000072"))), JsonSerializer.Serialize(sua.LichSuHoSo));
        Khang("KH-06 lịch sử hồ sơ ghi người thực hiện", dongSua is not null && !string.IsNullOrWhiteSpace(dongSua.NguoiThucHien), "thiếu người thực hiện");
        KhangBang("KH-06 lịch sử lưu trú giữ nguyên sau khi sửa hồ sơ", 3, sua.LichSuLuuTru.Count);
        KetThuc();
    }


    [Fact]
    public async Task KH07_CapNhat_NhatKy_VaKhachCoTaiKhoan()
    {
        await DangNhapCacVaiTroAsync();
        var g = await TaoOkAsync("Zeph Cập Nhật", "0395100080", "079510000080", "capnhat.zeph@example.com", "Địa chỉ cũ");

        var khongDoi = Mong("KH-07 sửa không đổi gì", await SuaAsync(g.MaKhach, g.HoTen, g.SoDT, g.CCCD, g.Email, g.DiaChi), HttpStatusCode.OK);
        var nkKhongDoi = (await NhatKyAsync($"q={g.MaKhach}")).Where(x => x.HanhDong == "CAP_NHAT_KHACH").ToList();
        Khang("KH-07 không đổi gì: nhật ký ghi 'không có thay đổi' (hoặc không ghi)", nkKhongDoi.All(x => x.ChiTiet is not null && x.ChiTiet.Contains("không có thay đổi")), JsonSerializer.Serialize(nkKhongDoi.Select(x => x.ChiTiet)));

        var sua = Mong("KH-07 sửa đủ trường", await SuaAsync(g.MaKhach, "Zeph Cập Nhật Mới", "0395100081", "079510000081", "moi.zeph@example.com", "Địa chỉ mới"), HttpStatusCode.OK).Doc<GuestDto>()!;
        KhangBang("KH-07 họ tên đã đổi", "Zeph Cập Nhật Mới", sua.HoTen);
        KhangBang("KH-07 SĐT đã đổi", "0395100081", sua.SoDT);
        KhangBang("KH-07 CCCD đã đổi", "079510000081", sua.CCCD);
        var nk = (await NhatKyAsync($"q={g.MaKhach}")).Where(x => x.HanhDong == "CAP_NHAT_KHACH" && x.ChiTiet!.Contains("hoTen")).ToList();
        Khang("KH-07 nhật ký ghi từng trường cũ -> mới", nk.Any(x => x.ChiTiet!.Contains("soDT: 0395100080 -> 0395100081") && x.ChiTiet.Contains("diaChi: Địa chỉ cũ -> Địa chỉ mới")), JsonSerializer.Serialize(nk.Select(x => x.ChiTiet)));
        Khang("KH-07 nhật ký không lộ CCCD", nk.All(x => !x.ChiTiet!.Contains("079510000081") && !x.ChiTiet.Contains("079510000080")), JsonSerializer.Serialize(nk.Select(x => x.ChiTiet)));
        Khang("KH-07 tìm theo SĐT cũ không còn thấy", !Ma(await TimAsync("q=0395100080")).Contains(g.MaKhach), "vẫn tìm thấy theo SĐT cũ");
        Khang("KH-07 tìm theo SĐT mới thấy", Ma(await TimAsync("q=0395100081")).Contains(g.MaKhach), "không tìm thấy theo SĐT mới");

        var xoa = Mong("KH-07 xóa CCCD/email/địa chỉ", await SuaAsync(g.MaKhach, sua.HoTen, sua.SoDT, "", "", ""), HttpStatusCode.OK).Doc<GuestDto>()!;
        Khang("KH-07 CCCD/email về null", xoa.CCCD is null && xoa.Email is null, $"cccd='{xoa.CCCD}' email='{xoa.Email}'");

        var soDtTk = await TaoKhachDangNhapAsync("0395100082");
        var khachTk = (await TimAsync($"q={soDtTk}")).Single();
        var maTk = khachTk.GetProperty("maKhach").GetString()!;
        var khac = await TaoOkAsync("Zeph Email Khác", "0395100083", email: "khac.zeph@example.com");
        Mong("KH-07 sửa email khách-có-tài-khoản sang email của tài khoản khác", await SuaAsync(maTk, khachTk.GetProperty("hoTen").GetString(), soDtTk, null, "0395100082@deep.test"), HttpStatusCode.OK);
        var tkKhac = await TaoKhachDangNhapAsync("0395100084");
        var tkKhacMa = (await TimAsync($"q={tkKhac}")).Single().GetProperty("maKhach").GetString()!;
        Mong("KH-07 đặt email trùng email tài khoản khác → 409", await SuaAsync(tkKhacMa, "Khách Deep 0395100084", tkKhac, null, "0395100082@deep.test"), HttpStatusCode.Conflict, "EMAIL_DA_TON_TAI");
        Mong("KH-07 hồ sơ chưa có tài khoản dùng email trùng thì được", await SuaAsync(khac.MaKhach, khac.HoTen, khac.SoDT, null, "0395100082@deep.test"), HttpStatusCode.OK);
        Mong("KH-07 đổi SĐT khách có tài khoản", await SuaAsync(maTk, khachTk.GetProperty("hoTen").GetString(), "0395100085", null, "0395100082@deep.test"), HttpStatusCode.OK);
        var dnCu = await Client.PostAsync("/api/v1/auth/login", System.Net.Http.Json.JsonContent.Create(new { tenDangNhap = soDtTk, matKhau = "KhachDeep@2026" }));
        Khang("KH-07 khách có tài khoản vẫn đăng nhập được sau khi quản lý đổi SĐT hồ sơ", dnCu.StatusCode == HttpStatusCode.OK, $"đăng nhập bằng SĐT cũ trả {(int)dnCu.StatusCode}");
        KetThuc();
    }


    [Fact]
    public async Task KH08_BaoMat_TiemNhap_VaGanThamSo()
    {
        await DangNhapCacVaiTroAsync();
        var a = await TaoOkAsync("Zeph Bảo Mật", "0395100090", "079510000090");

        var kq = await ThuAsync(HttpMethod.Post, G, AuthQuanLy, raw: "{\"maKhach\":\"" + a.MaKhach + "\",\"hoTen\":\"Zeph Ghi Đè\",\"soDT\":\"0395100091\"}");
        Mong("KH-08 body có maKhach lạ khi tạo", kq, HttpStatusCode.Created);
        var moi = kq.Doc<GuestDto>();
        Khang("KH-08 mã khách do hệ thống cấp, không nhận từ body", moi is not null && moi.MaKhach != a.MaKhach, $"mã trả về {moi?.MaKhach}");
        var sau = (await ThuAsync(HttpMethod.Get, $"{G}/{a.MaKhach}", AuthQuanLy)).Doc<GuestDetailDto>()!;
        KhangBang("KH-08 khách cũ không bị ghi đè", "Zeph Bảo Mật", sau.HoTen);

        var b = await TaoOkAsync("Zeph Bảo Mật Hai", "0395100092", "079510000092");
        Mong("KH-08 sửa: body có maKhach của người khác", await ThuAsync(HttpMethod.Put, $"{G}/{b.MaKhach}", AuthQuanLy, raw: "{\"maKhach\":\"" + a.MaKhach + "\",\"hoTen\":\"Bị Đổi\",\"soDT\":\"0395100092\"}"), HttpStatusCode.OK);
        KhangBang("KH-08 chỉ khách theo đường dẫn bị sửa (A giữ nguyên)", "Zeph Bảo Mật", (await ThuAsync(HttpMethod.Get, $"{G}/{a.MaKhach}", AuthQuanLy)).Doc<GuestDetailDto>()!.HoTen);

        foreach (var chuoi in new[] { "'; DROP TABLE Khachs;--", "<script>alert(1)</script>", "' OR '1'='1", "=cmd|' /C calc'!A0", "${jndi:ldap://x}" })
        {
            var t = await TaoAsync(AuthQuanLy, "Zeph " + chuoi, "0395100093" + (Math.Abs(chuoi.GetHashCode()) % 10), diaChi: chuoi);
            Khang($"KH-08 chuỗi tấn công '{Cat(chuoi, 15)}' không gây 500", (int)t.Status < 500, t.Raw);
        }
        Mong("KH-08 bảng Khachs vẫn còn sau thử SQL injection", await ThuAsync(HttpMethod.Get, G, AuthQuanLy), HttpStatusCode.OK);
        Mong("KH-08 đường dẫn mã khách chứa ký tự lạ", await ThuAsync(HttpMethod.Get, $"{G}/KH01'%20OR%201=1--", AuthQuanLy), HttpStatusCode.NotFound);
        Mong("KH-08 đường dẫn mã khách quá dài", await ThuAsync(HttpMethod.Get, $"{G}/{new string('K', 3000)}", AuthQuanLy), HttpStatusCode.NotFound);
        Mong("KH-08 content-type sai (text/plain)", await ThuAsyncText(HttpMethod.Post, G, AuthQuanLy, "hoTen=A"), HttpStatusCode.UnsupportedMediaType);
        KetThuc();
    }

    private async Task<KetQua> ThuAsyncText(HttpMethod method, string url, AuthenticationHeaderValue? auth, string text)
    {
        using var request = new HttpRequestMessage(method, url) { Content = new StringContent(text, System.Text.Encoding.UTF8, "text/plain") };
        request.Headers.Authorization = auth;
        var response = await Client.SendAsync(request);
        return new KetQua(response.StatusCode, null, await response.Content.ReadAsStringAsync());
    }


    [Fact]
    public async Task KH09_DongThoi_KhongTaoTrungSDTCCCD()
    {
        await DangNhapCacVaiTroAsync();
        var tao = await ChayDongThoiAsync(8, i => GuiAsync(HttpMethod.Post, G, i % 2 == 0 ? AuthQuanLy : AuthLeTan, new { hoTen = $"Zeph Song Song {i}", soDT = "0395100100", cccd = $"07951000010{i}" }));
        KhangBang("KH-09 8 request tạo cùng SĐT: số thành công", 1, tao.Count(x => x.Status == HttpStatusCode.Created));
        Khang("KH-09 phần còn lại là 409 (không 500)", tao.Where(x => x.Status != HttpStatusCode.Created).All(x => x.Status == HttpStatusCode.Conflict), MoTa(tao));
        KhangBang("KH-09 chỉ một hồ sơ mang SĐT đó", 1, (await TimAsync("q=0395100100&pageSize=100")).Count);

        var taoCccd = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Post, G, AuthQuanLy, new { hoTen = $"Zeph Song Song CCCD {i}", soDT = $"039510011{i}", cccd = "079510000110" }));
        KhangBang("KH-09 6 request tạo cùng CCCD: số thành công", 1, taoCccd.Count(x => x.Status == HttpStatusCode.Created));
        Khang("KH-09 CCCD: phần còn lại 409", taoCccd.Where(x => x.Status != HttpStatusCode.Created).All(x => x.Status == HttpStatusCode.Conflict), MoTa(taoCccd));

        var a = await TaoOkAsync("Zeph Sửa Song Song A", "0395100120", "079510000120");
        var b = await TaoOkAsync("Zeph Sửa Song Song B", "0395100121", "079510000121");
        var sua = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Put, $"{G}/{(i % 2 == 0 ? a.MaKhach : b.MaKhach)}", AuthQuanLy, new { hoTen = "Zeph Sửa", soDT = "0395100122", cccd = (string?)null }));
        KhangBang("KH-09 sửa 2 khách sang cùng 1 SĐT: số hồ sơ mang SĐT đó", 1, (await TimAsync("q=0395100122&pageSize=100")).Count);
        var c = await TaoOkAsync("Zeph Sửa CCCD C", "0395100123", "079510000123");
        var d = await TaoOkAsync("Zeph Sửa CCCD D", "0395100124", "079510000124");
        var suaCccd = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Put, $"{G}/{(i % 2 == 0 ? c.MaKhach : d.MaKhach)}", AuthQuanLy, new { hoTen = "Zeph Sửa", soDT = i % 2 == 0 ? "0395100123" : "0395100124", cccd = "079510000125" }));
        var coCccd = await TimAsync("q=079510000125&pageSize=100");
        KhangBang("KH-09 sửa 2 khách sang cùng 1 CCCD: số hồ sơ mang CCCD đó", 1, coCccd.Count);
        KetThuc();
    }
}
