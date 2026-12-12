using System.Net;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.System;
using HotelNoSQL.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerDeepBackupTests : ManagerDeep3Base, IAsyncLifetime
{
    private const string B = "/api/v1/system/backups";
    private readonly List<string> _thuMucs = new();

    public ManagerDeepBackupTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var t in _thuMucs)
        {
            try { Directory.Delete(t, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private string ThuMuc(string ten = "")
    {
        var goc = Path.Combine(Path.GetTempPath(), "hotelnosql-d3-" + Guid.NewGuid().ToString("N")[..8]);
        var t = ten.Length == 0 ? goc : Path.Combine(goc, ten);
        Directory.CreateDirectory(t);
        _thuMucs.Add(goc);
        return t;
    }

    private async Task<BackupHistoryDto> SaoLuuOkAsync(string? thuMuc = null)
    {
        var kq = await ThuAsync(HttpMethod.Post, B, AuthQuanLy, new { thuMuc });
        Assert.True(kq.Status == HttpStatusCode.Created, $"sao lưu: {(int)kq.Status} {kq.Raw}");
        return kq.Doc<BackupHistoryDto>()!;
    }

    private async Task<List<BackupHistoryDto>> LichSuAsync() => (await GetAsync(B, AuthQuanLy)).Doc<List<BackupHistoryDto>>()!;

    private static string TenCsdl => new SqlConnectionStringBuilder(IntegrationTestFixture.ConnectionString).InitialCatalog;

    private static async Task ChayMasterAsync(string sql)
    {
        var master = new SqlConnectionStringBuilder(IntegrationTestFixture.ConnectionString) { InitialCatalog = "master" };
        await using var conn = new SqlConnection(master.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandTimeout = 120;
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }


    [Fact]
    public async Task SL01_MoiEndpointChiQuanLy()
    {
        await DangNhapCacVaiTroAsync();
        var khach = await DangNhapKhachAsync("0396400001");
        var thuMuc = ThuMuc();
        var ban = await SaoLuuOkAsync(thuMuc);
        var sai = new { duongDanFile = Path.Combine(thuMuc, "khong-co.bak"), lyDo = "x", xacNhanTenCSDL = "x" };

        var dong = ChiQuanLy(khach).ToArray();
        await MaTranAsync("SL-01 lịch sử", HttpMethod.Get, B, null, dong);
        await MaTranAsync("SL-01 thư mục mặc định", HttpMethod.Get, $"{B}/settings", null, dong);
        await MaTranAsync("SL-01 xem trước phục hồi (lịch sử)", HttpMethod.Get, $"{B}/{ban.MaLichSu}/restore-preview", null, dong);
        await MaTranAsync("SL-01 kiểm tra bản sao lưu", HttpMethod.Post, $"{B}/{ban.MaLichSu}/verify", null, dong);
        await MaTranAsync("SL-01 kiểm tra file", HttpMethod.Post, $"{B}/verify-file", new { duongDanFile = ban.DuongDanFile }, dong);
        await MaTranAsync("SL-01 xem trước phục hồi (file)", HttpMethod.Post, $"{B}/restore-file-preview", new { duongDanFile = ban.DuongDanFile }, dong);
        var ghi = ChiQuanLy(khach, HttpStatusCode.BadRequest).ToArray();
        await MaTranAsync("SL-01 phục hồi (lịch sử) — thiếu lý do", HttpMethod.Post, $"{B}/{ban.MaLichSu}/restore", new { }, ghi);
        await MaTranAsync("SL-01 phục hồi (file) — thiếu lý do", HttpMethod.Post, $"{B}/restore-file", new { duongDanFile = ban.DuongDanFile }, ghi);
        await MaTranAsync("SL-01 sao lưu", HttpMethod.Post, B, new { thuMuc }, ChiQuanLy(khach, HttpStatusCode.Created));
        KetThuc();
    }


    [Fact]
    public async Task SL02_SaoLuu_KetQuaDayDuVaTenThuMucDacBiet()
    {
        await DangNhapCacVaiTroAsync();
        var thuMuc = ThuMuc("Sao lưu D3 (thử) #1 & dấu");
        var truoc = await LichSuAsync();
        var ban = await SaoLuuOkAsync(thuMuc);
        KhangBang("SL-02 kết quả", "THANH_CONG", ban.KetQua);
        KhangBang("SL-02 loại thao tác", "SAO_LUU", ban.LoaiThaoTac);
        KhangBang("SL-02 nguồn kích hoạt", "THU_CONG", ban.NguonKichHoat);
        Khang("SL-02 file nằm đúng thư mục đã chọn, đúng định dạng tên", Path.GetDirectoryName(ban.DuongDanFile) == thuMuc.TrimEnd('\\') && System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(ban.DuongDanFile!), @"^HotelNoSQL_\d{8}_\d{6}_\d{3}_[0-9a-f]{4}\.bak$"), ban.DuongDanFile ?? "(null)");
        Khang("SL-02 file tồn tại, kích thước khớp bản ghi", ban.DuongDanFile is not null && File.Exists(ban.DuongDanFile) && new FileInfo(ban.DuongDanFile).Length == ban.KichThuocBytes && ban.KichThuocBytes > 0, $"{ban.KichThuocBytes}");
        KhangBang("SL-02 đã kiểm tra toàn vẹn ngay sau sao lưu", true, ban.DaKiemTraHopLe);
        Khang("SL-02 ghi thời lượng", ban.ThoiLuongMs is > 0, $"{ban.ThoiLuongMs}");
        KhangBang("SL-02 tên CSDL", TenCsdl, ban.TenCSDL);
        KhangBang("SL-02 tài khoản thực hiện", "quanly", ban.MaTaiKhoan);
        var sau = await LichSuAsync();
        KhangBang("SL-02 lịch sử tăng đúng 1 dòng", truoc.Count + 1, sau.Count);
        KhangBang("SL-02 dòng mới nhất đứng đầu", ban.MaLichSu, sau[0].MaLichSu);
        Khang("SL-02 lịch sử có tên người làm (không phải tên đăng nhập thô) và cờ FileTonTai", sau[0].FileTonTai == true && !string.IsNullOrWhiteSpace(sau[0].NguoiLam), sau[0].NguoiLam ?? "(null)");
        var kt = await ThuAsync(HttpMethod.Post, $"{B}/verify-file", AuthQuanLy, new { duongDanFile = ban.DuongDanFile });
        Mong("SL-02 kiểm tra file vừa tạo", kt, HttpStatusCode.OK);
        if (kt.Status == HttpStatusCode.OK)
        {
            var v = kt.Doc<BackupVerifyResultDto>()!;
            KhangBang("SL-02 hợp lệ", true, v.HopLe); KhangBang("SL-02 đúng CSDL", true, v.DungCSDL);
            KhangBang("SL-02 tên CSDL trong file", TenCsdl, v.TenCSDLTrongFile);
        }
        var nk = await NhatKyAsync("q=/api/v1/system/backups&taiKhoan=quanly");
        Khang("SL-02 nhật ký hoạt động có dòng sao lưu (nhóm HE_THONG)", nk.Any(l => l.HanhDong == "POST_/api/v1/system/backups" && l.Nhom == "HE_THONG" && l.KetQua == "THANH_CONG"), string.Join(",", nk.Select(l => l.HanhDong).Distinct()));
        KetThuc();
    }

    [Fact]
    public async Task SL02b_SaoLuu_ThuMucSaiBaoLoi4xxKhongGhiLichSuThatBai()
    {
        await DangNhapCacVaiTroAsync();
        var thuMuc = ThuMuc();
        var tep = Path.Combine(thuMuc, "la-mot-tep.txt");
        File.WriteAllText(tep, "x");
        var truoc = (await LichSuAsync()).Count;
        var ca = new (string Ma, string Json)[]
        {
            ("đường dẫn tương đối", "{\"thuMuc\":\"sao-luu\\\\tuong-doi\"}"),
            ("đường dẫn tương đối kiểu ..\\", "{\"thuMuc\":\"..\\\\..\\\\x\"}"),
            ("ký tự cấm < > |", "{\"thuMuc\":\"C:\\\\sao<luu>|x\"}"),
            ("ký tự NUL", "{\"thuMuc\":\"C:\\\\a\\u0000b\"}"),
            ("thư mục trùng tên một tệp", "{\"thuMuc\":\"" + tep.Replace("\\", "\\\\") + "\\\\con\"}"),
            ("ổ đĩa không tồn tại", "{\"thuMuc\":\"Q:\\\\khong\\\\co\\\\o\\\\dia\"}"),
            ("đường dẫn 400 ký tự", "{\"thuMuc\":\"" + thuMuc.Replace("\\", "\\\\") + "\\\\" + string.Join("\\\\", Enumerable.Repeat(new string('d', 50), 8)) + "\"}"),
            ("thuMuc là số", "{\"thuMuc\":123}"),
            ("thuMuc là mảng", "{\"thuMuc\":[\"a\"]}"),
            ("JSON hỏng", "{\"thuMuc\":"),
        };
        foreach (var (ma, json) in ca)
        {
            var kq = await ThuAsync(HttpMethod.Post, B, AuthQuanLy, raw: json);
            MongLoi4xx($"SL-02b {ma}", kq);
            Khong5xx($"SL-02b {ma}", kq);
        }
        KhangBang("SL-02b đầu vào sai không ghi dòng 'thất bại' vào lịch sử", truoc, (await LichSuAsync()).Count);

        var macDinh = (await GetAsync($"{B}/settings", AuthQuanLy)).Doc<BackupSettingsDto>()!.ThuMucMacDinh;
        Khang("SL-02b thư mục mặc định không rỗng và là đường dẫn tuyệt đối", !string.IsNullOrWhiteSpace(macDinh) && Path.IsPathFullyQualified(macDinh), macDinh);
        var rong = await ThuAsync(HttpMethod.Post, B, AuthQuanLy, raw: "{\"thuMuc\":\"   \"}");
        Mong("SL-02b thuMuc toàn khoảng trắng → thư mục mặc định", rong, HttpStatusCode.Created);
        if (rong.Status == HttpStatusCode.Created) KhangBang("SL-02b thư mục mặc định được dùng", macDinh.TrimEnd('\\'), Path.GetDirectoryName(rong.Doc<BackupHistoryDto>()!.DuongDanFile)!.TrimEnd('\\'));
        var coNhay = await ThuAsync(HttpMethod.Post, B, AuthQuanLy, raw: "{\"thuMuc\":\"\\\"" + thuMuc.Replace("\\", "\\\\") + "\\\"\"}");
        Mong("SL-02b thuMuc bọc trong dấu nháy → cắt dấu nháy", coNhay, HttpStatusCode.Created);
        Mong("SL-02b body rỗng → dùng mặc định", await ThuAsync(HttpMethod.Post, B, AuthQuanLy, raw: "{}"), HttpStatusCode.Created);
        var khongBody = await ThuAsync(HttpMethod.Post, B, AuthQuanLy);
        Mong("SL-02b không gửi body → dùng mặc định", khongBody, HttpStatusCode.Created);
        KetThuc();
    }

    [Fact]
    public async Task SL03_SaoLuuLienTiepVaDongThoi_MoiBanMotFileRiengBiet()
    {
        await DangNhapCacVaiTroAsync();
        var thuMuc = ThuMuc();
        var a = await SaoLuuOkAsync(thuMuc);
        var b = await SaoLuuOkAsync(thuMuc);
        Khang("SL-03 hai lần sao lưu liên tiếp ra hai file khác nhau (không ghi đè bản trước)", a.DuongDanFile != b.DuongDanFile, $"{a.DuongDanFile} / {b.DuongDanFile}");
        var kq = await ChayDongThoiAsync(4, _ => GuiAsync(HttpMethod.Post, B, AuthQuanLy, new { thuMuc }));
        var ok = kq.Where(x => x.Status == HttpStatusCode.Created).Select(x => JsonDocument.Parse(x.Body).RootElement.GetProperty("data").GetProperty("duongDanFile").GetString()).ToList();
        Khang("SL-03 sao lưu đồng thời: không lỗi 5xx", kq.All(x => (int)x.Status < 500), MoTa(kq));
        KhangBang("SL-03 sao lưu đồng thời: mỗi bản thành công có đường dẫn riêng", ok.Count, ok.Distinct().Count());
        foreach (var f in ok.Distinct()) Khang($"SL-03 file {Path.GetFileName(f)} tồn tại", File.Exists(f), "");
        KhangBang("SL-03 số file .bak trong thư mục = số bản thành công", 2 + ok.Count, Directory.GetFiles(thuMuc, "*.bak").Length);
        KetThuc();
    }


    [Fact]
    public async Task SL04_FileKhongPhaiBanSaoLuuHoacKhacCsdl_BiChanTruocKhiGhiDe()
    {
        await DangNhapCacVaiTroAsync();
        var thuMuc = ThuMuc();
        var ban = await SaoLuuOkAsync(thuMuc);
        var phongTruoc = (await GetAsync("/api/v1/rooms", AuthQuanLy)).Data().GetArrayLength();

        var van = Path.Combine(thuMuc, "van-ban.bak"); File.WriteAllText(van, "đây không phải bản sao lưu SQL Server");
        var rong = Path.Combine(thuMuc, "rong.bak"); File.WriteAllBytes(rong, Array.Empty<byte>());
        var cut = Path.Combine(thuMuc, "cut.bak"); File.WriteAllBytes(cut, File.ReadAllBytes(ban.DuongDanFile!).Take(20_000).ToArray());
        var hoa = Path.Combine(thuMuc, "VIET-HOA.BAK"); File.Copy(ban.DuongDanFile!, hoa);

        foreach (var (ma, f) in new[] { ("văn bản đặt tên .bak", van), ("tệp rỗng", rong), ("bản sao lưu bị cắt cụt", cut) })
        {
            var v = await ThuAsync(HttpMethod.Post, $"{B}/verify-file", AuthQuanLy, new { duongDanFile = f });
            Mong($"SL-04 kiểm tra {ma}", v, HttpStatusCode.OK);
            Khong5xx($"SL-04 kiểm tra {ma}", v);
            if (v.Status == HttpStatusCode.OK) KhangBang($"SL-04 {ma}: không hợp lệ", false, v.Doc<BackupVerifyResultDto>()!.HopLe);
            var xt = await ThuAsync(HttpMethod.Post, $"{B}/restore-file-preview", AuthQuanLy, new { duongDanFile = f });
            Mong($"SL-04 xem trước phục hồi {ma}", xt, HttpStatusCode.OK);
            if (xt.Status == HttpStatusCode.OK) KhangBang($"SL-04 {ma}: xem trước báo KHÔNG sẵn sàng", false, xt.Doc<RestorePreviewDto>()!.SanSang);
            var kp = await ThuAsync(HttpMethod.Post, $"{B}/restore-file", AuthQuanLy, new { duongDanFile = f, lyDo = "Kiểm thử cổng chặn", xacNhanTenCSDL = TenCsdl });
            Mong($"SL-04 phục hồi từ {ma}", kp, HttpStatusCode.Conflict, "BAN_SAO_LUU_HONG");
        }
        var dung = await ThuAsync(HttpMethod.Post, $"{B}/verify-file", AuthQuanLy, new { duongDanFile = hoa });
        Mong("SL-04 đuôi .BAK viết hoa vẫn được chấp nhận", dung, HttpStatusCode.OK);
        if (dung.Status == HttpStatusCode.OK) KhangBang("SL-04 .BAK hợp lệ", true, dung.Doc<BackupVerifyResultDto>()!.HopLe);
        var xtDung = await ThuAsync(HttpMethod.Post, $"{B}/restore-file-preview", AuthQuanLy, new { duongDanFile = "\"" + ban.DuongDanFile + "\"" });
        Mong("SL-04 đường dẫn bọc dấu nháy (dán từ Explorer) được cắt nháy", xtDung, HttpStatusCode.OK);
        if (xtDung.Status == HttpStatusCode.OK)
        {
            var x = xtDung.Doc<RestorePreviewDto>()!;
            KhangBang("SL-04 xem trước bản tốt: sẵn sàng", true, x.SanSang);
            KhangBang("SL-04 xem trước: tên CSDL", TenCsdl, x.TenCSDL);
            Khang("SL-04 xem trước có cảnh báo mất dữ liệu + ngắt kết nối + bản an toàn", x.CanhBao.Count >= 3, string.Join(" | ", x.CanhBao));
            Khang("SL-04 xem trước nêu thời điểm bản sao lưu", x.ThoiDiemBanSaoLuu is not null, "");
            Khang("SL-04 số thao tác sẽ mất không âm", x.SoThaoTacSeMat >= 0 && x.SoDatPhongMoiSeMat >= 0 && x.SoHoaDonMoiSeMat >= 0, "");
        }

        const string tenKhac = "HotelNoSQL_D3Khac";
        var fileKhac = Path.Combine(thuMuc, "khac.bak");
        await ChayMasterAsync($"IF DB_ID(N'{tenKhac}') IS NOT NULL BEGIN ALTER DATABASE [{tenKhac}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{tenKhac}]; END; CREATE DATABASE [{tenKhac}];");
        try
        {
            await ChayMasterAsync($"BACKUP DATABASE [{tenKhac}] TO DISK = N'{fileKhac.Replace("'", "''")}' WITH INIT, CHECKSUM");
            var v = await ThuAsync(HttpMethod.Post, $"{B}/verify-file", AuthQuanLy, new { duongDanFile = fileKhac });
            Mong("SL-04 kiểm tra bản sao lưu CSDL khác", v, HttpStatusCode.OK);
            if (v.Status == HttpStatusCode.OK)
            {
                var d = v.Doc<BackupVerifyResultDto>()!;
                KhangBang("SL-04 CSDL khác: file toàn vẹn", true, d.HopLe); KhangBang("SL-04 CSDL khác: DungCSDL = false", false, d.DungCSDL);
                Khang("SL-04 CSDL khác: thông báo nêu tên hai CSDL", (d.ThongBao ?? "").Contains(tenKhac) && (d.ThongBao ?? "").Contains(TenCsdl), d.ThongBao ?? "");
            }
            var xt = await ThuAsync(HttpMethod.Post, $"{B}/restore-file-preview", AuthQuanLy, new { duongDanFile = fileKhac });
            if (xt.Status == HttpStatusCode.OK) KhangBang("SL-04 CSDL khác: xem trước KHÔNG sẵn sàng", false, xt.Doc<RestorePreviewDto>()!.SanSang);
            Mong("SL-04 phục hồi từ bản sao lưu CSDL khác bị chặn", await ThuAsync(HttpMethod.Post, $"{B}/restore-file", AuthQuanLy, new { duongDanFile = fileKhac, lyDo = "Thử", xacNhanTenCSDL = TenCsdl }), HttpStatusCode.Conflict, "BAN_SAO_LUU_KHAC_CSDL");
        }
        finally
        {
            await ChayMasterAsync($"IF DB_ID(N'{tenKhac}') IS NOT NULL BEGIN ALTER DATABASE [{tenKhac}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{tenKhac}]; END;");
        }
        KhangBang("SL-04 CSDL đang chạy nguyên vẹn sau mọi lần bị chặn", phongTruoc, (await GetAsync("/api/v1/rooms", AuthQuanLy)).Data().GetArrayLength());
        Khang("SL-04 không có dòng PHUC_HOI nào được ghi", (await LichSuAsync()).All(x => x.LoaiThaoTac != "PHUC_HOI"), "");
        KetThuc();
    }

    [Fact]
    public async Task SL05_PhucHoi_CongChanDauVaoTruocKhiDungDenCsdl()
    {
        await DangNhapCacVaiTroAsync();
        var thuMuc = ThuMuc();
        var ban = await SaoLuuOkAsync(thuMuc);
        var kiemTra = await ThuAsync(HttpMethod.Post, $"{B}/{ban.MaLichSu}/verify", AuthQuanLy);
        var phongTruoc = (await GetAsync("/api/v1/rooms", AuthQuanLy)).Data().GetArrayLength();
        string R(int ma) => $"{B}/{ma}/restore";

        Mong("SL-05 không gửi body", await ThuAsync(HttpMethod.Post, R(ban.MaLichSu), AuthQuanLy), HttpStatusCode.BadRequest, "THIEU_LY_DO");
        Mong("SL-05 lý do toàn khoảng trắng", await ThuAsync(HttpMethod.Post, R(ban.MaLichSu), AuthQuanLy, new { lyDo = "    ", xacNhanTenCSDL = TenCsdl }), HttpStatusCode.BadRequest, "THIEU_LY_DO");
        Mong("SL-05 thiếu xác nhận tên CSDL", await ThuAsync(HttpMethod.Post, R(ban.MaLichSu), AuthQuanLy, new { lyDo = "Thử" }), HttpStatusCode.BadRequest, "XAC_NHAN_KHONG_DUNG");
        Mong("SL-05 xác nhận sai tên CSDL", await ThuAsync(HttpMethod.Post, R(ban.MaLichSu), AuthQuanLy, new { lyDo = "Thử", xacNhanTenCSDL = TenCsdl + "x" }), HttpStatusCode.BadRequest, "XAC_NHAN_KHONG_DUNG");
        Mong("SL-05 xác nhận bằng tên rỗng", await ThuAsync(HttpMethod.Post, R(ban.MaLichSu), AuthQuanLy, new { lyDo = "Thử", xacNhanTenCSDL = "" }), HttpStatusCode.BadRequest, "XAC_NHAN_KHONG_DUNG");
        Mong("SL-05 xác nhận kiểu SQL injection", await ThuAsync(HttpMethod.Post, R(ban.MaLichSu), AuthQuanLy, new { lyDo = "Thử", xacNhanTenCSDL = "]; DROP DATABASE x;--" }), HttpStatusCode.BadRequest, "XAC_NHAN_KHONG_DUNG");
        Mong("SL-05 mã lịch sử không tồn tại", await ThuAsync(HttpMethod.Post, R(999999), AuthQuanLy, new { lyDo = "Thử", xacNhanTenCSDL = TenCsdl }), HttpStatusCode.NotFound, "KHONG_TIM_THAY_LICH_SU_SAO_LUU");
        Mong("SL-05 mã lịch sử âm", await ThuAsync(HttpMethod.Post, R(-1), AuthQuanLy, new { lyDo = "Thử", xacNhanTenCSDL = TenCsdl }), HttpStatusCode.NotFound);
        MongLoi4xx("SL-05 mã lịch sử không phải số", await ThuAsync(HttpMethod.Post, $"{B}/abc/restore", AuthQuanLy, new { lyDo = "Thử" }));
        Khong5xx("SL-05 mã lịch sử tràn int", await ThuAsync(HttpMethod.Post, $"{B}/99999999999/restore", AuthQuanLy, new { lyDo = "Thử" }));
        var lsKt = (await LichSuAsync()).FirstOrDefault(x => x.LoaiThaoTac == "KIEM_TRA");
        if (lsKt is not null)
        {
            Mong("SL-05 phục hồi từ dòng 'kiểm tra'", await ThuAsync(HttpMethod.Post, R(lsKt.MaLichSu), AuthQuanLy, new { lyDo = "Thử", xacNhanTenCSDL = TenCsdl }), HttpStatusCode.Conflict, "BAN_SAO_LUU_KHONG_HOP_LE");
            Mong("SL-05 kiểm tra dòng 'kiểm tra'", await ThuAsync(HttpMethod.Post, $"{B}/{lsKt.MaLichSu}/verify", AuthQuanLy), HttpStatusCode.Conflict, "BAN_SAO_LUU_KHONG_HOP_LE");
        }
        Mong("SL-05 xem trước phục hồi: mã không tồn tại", await GetAsync($"{B}/999999/restore-preview", AuthQuanLy), HttpStatusCode.NotFound);
        MongLoi4xx("SL-05 xem trước phục hồi: không gửi duongDanFile", await ThuAsync(HttpMethod.Post, $"{B}/restore-file-preview", AuthQuanLy, new { }));
        MongLoi4xx("SL-05 xem trước phục hồi: body null", await ThuAsync(HttpMethod.Post, $"{B}/restore-file-preview", AuthQuanLy, raw: "null"));
        var duong = new[]
        {
            "", "   ", "C:", "C:\\", "C:\\*.bak", "C:\\a?.bak", "C:\\a.bak:ads", "\\\\.\\C:\\x.bak", "\\\\?\\C:\\x.bak", "C:\\CON.bak", "C:\\NUL.bak", "C:\\a\\..\\..\\..\\Windows\\win.ini.bak",
            "http://example.com/x.bak", "file:///C:/x.bak", "C:\\" + new string('a', 300) + ".bak", "C:\\a\u0000.bak", "~\\x.bak", "%TEMP%\\x.bak"
        };
        foreach (var d in duong)
        {
            var kq = await ThuAsync(HttpMethod.Post, $"{B}/verify-file", AuthQuanLy, new { duongDanFile = d });
            MongLoi4xx($"SL-05 kiểm tra đường dẫn '{(d.Length > 30 ? d[..30] + "…" : d).Replace("\0", "\\0")}'", kq);
            Khong5xx($"SL-05 kiểm tra đường dẫn '{(d.Length > 30 ? d[..30] + "…" : d).Replace("\0", "\\0")}'", kq);
        }
        var dongHo = System.Diagnostics.Stopwatch.StartNew();
        var unc = await ThuAsync(HttpMethod.Post, $"{B}/verify-file", AuthQuanLy, new { duongDanFile = "\\\\localhost\\d3khongco$\\x.bak" });
        dongHo.Stop();
        MongLoi4xx("SL-05 đường dẫn mạng (UNC) không tồn tại", unc);
        Khang("SL-05 đường dẫn UNC trả lời dưới 15 giây", dongHo.ElapsedMilliseconds < 15_000, $"{dongHo.ElapsedMilliseconds} ms");
        KhangBang("SL-05 CSDL nguyên vẹn", phongTruoc, (await GetAsync("/api/v1/rooms", AuthQuanLy)).Data().GetArrayLength());
        Khang("SL-05 không có dòng PHUC_HOI nào", (await LichSuAsync()).All(x => x.LoaiThaoTac != "PHUC_HOI"), "");
        Khang("SL-05 kiểm tra bản vừa sao lưu hợp lệ", kiemTra.Status == HttpStatusCode.OK && kiemTra.Doc<BackupVerifyResultDto>()!.HopLe, kiemTra.Raw);
        KetThuc();
    }




    [Fact]
    public async Task SL08_SaoLuuTrongKhiDangGhiDuLieu_KhongLoiVaBanSaoLuuHopLe()
    {
        await DangNhapCacVaiTroAsync();
        var thuMuc = ThuMuc();
        var (_, phongs) = await TaoLoaiPhongRiengAsync(AuthQuanLy, TenDuyNhat("D3 SL"), Enumerable.Range(0, 1).Select(_ => TenPhong()).ToArray());
        var ghi = Task.Run(async () =>
        {
            var kq = new List<(HttpStatusCode, string)>();
            for (var i = 0; i < 12; i++)
            {
                var r = await GuiAsync(HttpMethod.Post, "/api/v1/facilities", AuthQuanLy, new { ten = $"D3 Đang ghi {i} {Guid.NewGuid():N}"[..30], soLuong = 1, tinhTrang = "TOT", maPhong = phongs[0] });
                kq.Add((r.StatusCode, await r.Content.ReadAsStringAsync()));
            }
            return kq;
        });
        var ban = await ThuAsync(HttpMethod.Post, B, AuthQuanLy, new { thuMuc });
        var ketQuaGhi = await ghi;
        Mong("SL-08 sao lưu khi đang có người ghi dữ liệu", ban, HttpStatusCode.Created);
        Khang("SL-08 các thao tác ghi cùng lúc không lỗi 5xx", ketQuaGhi.All(x => (int)x.Item1 < 500), MoTa(ketQuaGhi.Where(x => (int)x.Item1 >= 500).ToList()));
        if (ban.Status == HttpStatusCode.Created) KhangBang("SL-08 bản sao lưu hợp lệ", true, ban.Doc<BackupHistoryDto>()!.DaKiemTraHopLe);
        KetThuc();
    }
}
