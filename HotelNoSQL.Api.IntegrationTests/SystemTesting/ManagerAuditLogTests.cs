using System.Net;
using System.Text.Json;
using HotelNoSQL.Api.DTOs.Bookings;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerAuditLogTests : ManagerTestBase
{
    private const string Url = "/api/v1/audit-logs";

    public ManagerAuditLogTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private sealed class Dong
    {
        public long MaNhatKy { get; set; }
        public DateTime ThoiGian { get; set; }
        public string TaiKhoan { get; set; } = "";
        public string? NguoiThucHien { get; set; }
        public string HanhDong { get; set; } = "";
        public string MoTaHanhDong { get; set; } = "";
        public string? DoiTuongTacDong { get; set; }
        public string? ChiTiet { get; set; }
        public string? ChiTietDeDoc { get; set; }
        public string KetQua { get; set; } = "";
        public string? MaLoi { get; set; }
    }

    private sealed class Trang
    {
        public List<Dong> Data { get; set; } = new();
        public MetaTrang Meta { get; set; } = new();
    }

    private sealed class MetaTrang
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalItems { get; set; }
        public int TotalPages { get; set; }
    }

    private async Task<Trang> XemAsync(string query = "")
    {
        var response = await GuiAsync(HttpMethod.Get, query.Length == 0 ? Url : $"{Url}?{query}", AuthQuanLy);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"GET {Url}?{query}: {(int)response.StatusCode} {raw}");
        return JsonSerializer.Deserialize<Trang>(raw, JsonWeb)!;
    }

    private async Task<string> LeTanTaoKhachAsync(string soDT)
    {
        await DangNhapCacVaiTroAsync();
        return await TaoKhachAsync(AuthLeTan, soDT);
    }


    [Fact]
    public async Task NK01_QuanLyXemDuoc_VaCoMetaPhanTrang()
    {
        await DangNhapCacVaiTroAsync();
        var kq = await XemAsync("pageSize=5");
        Assert.True(kq.Data.Count is > 0 and <= 5);
        Assert.Equal(1, kq.Meta.Page);
        Assert.Equal(5, kq.Meta.PageSize);
        Assert.True(kq.Meta.TotalItems >= kq.Data.Count);
        Assert.True(kq.Meta.TotalPages >= 1);
    }

    [Fact]
    public async Task NK02_LeTanBiTuChoi403()
    {
        await DangNhapCacVaiTroAsync();
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Get, Url, AuthLeTan));
    }

    [Fact]
    public async Task NK03_KhongDangNhap401()
    {
        var response = await Client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task NK04_LeTanCoGangXemNhatKy_BiGhiLaTuChoi()
    {
        await DangNhapCacVaiTroAsync();
        await StatusAsync(HttpMethod.Get, Url, AuthLeTan);
        var kq = await XemAsync("ketQua=TU_CHOI&taiKhoan=letan&q=audit-logs&pageSize=20");
        Assert.NotEmpty(kq.Data);
        Assert.All(kq.Data, d => { Assert.Equal("TU_CHOI", d.KetQua); Assert.Equal("letan", d.TaiKhoan); });
    }

    [Fact]
    public async Task NK05_NhatKyChiDoc_KhongCoPostPutDeletePatch()
    {
        await DangNhapCacVaiTroAsync();
        foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Delete, HttpMethod.Patch })
        {
            var status = await StatusAsync(method, Url, AuthQuanLy, new { });
            Assert.True(status is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound, $"{method} trả {(int)status}");
            status = await StatusAsync(method, $"{Url}/1", AuthQuanLy, new { });
            Assert.True(status is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound, $"{method} /1 trả {(int)status}");
        }
    }


    [Fact]
    public async Task NK06_ThaoTacCuaLeTanDuocGhi_DungNguoiHanhDongVaDoiTuong()
    {
        var maKhach = await LeTanTaoKhachAsync("0397000001");
        var kq = await XemAsync($"taiKhoan=letan&q={maKhach}&pageSize=50");
        var dong = kq.Data.FirstOrDefault(d => d.HanhDong == "TAO_KHACH" && d.DoiTuongTacDong == maKhach);
        Assert.NotNull(dong);
        Assert.Equal("letan", dong!.TaiKhoan);
        Assert.Equal("THANH_CONG", dong.KetQua);
        Assert.Equal("Tạo hồ sơ khách hàng", dong.MoTaHanhDong);
        Assert.Contains("Trần Thị Tân", dong.NguoiThucHien);
        Assert.Contains("0397000001", dong.ChiTiet);
    }

    [Fact]
    public async Task NK07_MoiNhatTruoc_ThoiGianGiamDan()
    {
        await DangNhapCacVaiTroAsync();
        var kq = await XemAsync("pageSize=40");
        Assert.True(kq.Data.Count > 1);
        for (var i = 1; i < kq.Data.Count; i++)
            Assert.True(kq.Data[i - 1].ThoiGian >= kq.Data[i].ThoiGian, "Nhật ký phải xếp mới nhất trước");
    }

    [Fact]
    public async Task NK08_DangNhapDuocGhi_KhongLoMatKhau()
    {
        await DangNhapCacVaiTroAsync();
        var kq = await XemAsync("taiKhoan=quanly&pageSize=200");
        Assert.NotEmpty(kq.Data);
        Assert.DoesNotContain(kq.Data, d => (d.ChiTiet ?? "").Contains("Demo@123") || (d.ChiTiet ?? "").Contains("$2a$"));
    }


    [Fact]
    public async Task NK09_LocTheoTaiKhoan_ChiTraDungTaiKhoan()
    {
        var maKhach = await LeTanTaoKhachAsync("0397000002");
        var kq = await XemAsync("taiKhoan=letan&pageSize=100");
        Assert.NotEmpty(kq.Data);
        Assert.All(kq.Data, d => Assert.Equal("letan", d.TaiKhoan));
        Assert.Contains(kq.Data, d => d.DoiTuongTacDong == maKhach);
        Assert.Empty((await XemAsync("taiKhoan=khong_co_tai_khoan_nay")).Data);
    }

    [Fact]
    public async Task NK10_LocTheoKetQua_KhongPhanBietHoaThuong()
    {
        await LeTanTaoKhachAsync("0397000003");
        var thanhCong = await XemAsync("ketQua=THANH_CONG&pageSize=100");
        Assert.NotEmpty(thanhCong.Data);
        Assert.All(thanhCong.Data, d => Assert.Equal("THANH_CONG", d.KetQua));
        Assert.NotEmpty((await XemAsync("ketQua=thanh_cong&pageSize=5")).Data);
    }

    [Fact]
    public async Task NK11_TrungSDT_BiGhiThatBaiKemMaLoi()
    {
        await LeTanTaoKhachAsync("0397000004");
        var lan2 = await GuiAsync(HttpMethod.Post, "/api/v1/guests", AuthLeTan,
            new { hoTen = "Khách trùng", soDT = "0397000004", cccd = "079299990004" });
        Assert.Equal(HttpStatusCode.Conflict, lan2.StatusCode);
        var kq = await XemAsync("ketQua=THAT_BAI&taiKhoan=letan&pageSize=50");
        Assert.NotEmpty(kq.Data);
        Assert.All(kq.Data, d => Assert.Equal("THAT_BAI", d.KetQua));
        Assert.Contains(kq.Data, d => !string.IsNullOrEmpty(d.MaLoi));
    }

    [Fact]
    public async Task NK12_TimTheoMoTaTiengViet_VaTheoMaDoiTuong()
    {
        var maKhach = await LeTanTaoKhachAsync("0397000005");
        var theoMoTa = await XemAsync("q=hồ sơ khách&pageSize=100");
        Assert.Contains(theoMoTa.Data, d => d.HanhDong == "TAO_KHACH");
        var theoMa = await XemAsync($"q={maKhach}&pageSize=100");
        Assert.Contains(theoMa.Data, d => d.DoiTuongTacDong == maKhach);
        Assert.Empty((await XemAsync("q=zzz_khong_ton_tai_zzz")).Data);
    }

    [Fact]
    public async Task NK13_LocTheoNgay_HomNayCoDong_NgayTuongLaiVaQuaKhuXaThiKhong()
    {
        await LeTanTaoKhachAsync("0397000006");
        var homNay = HomNay.ToString("yyyy-MM-dd");
        var hn = await XemAsync($"tuNgay={homNay}&denNgay={homNay}&pageSize=100");
        Assert.NotEmpty(hn.Data);
        Assert.All(hn.Data, d => Assert.Equal(HomNay, DateOnly.FromDateTime(d.ThoiGian)));
        Assert.Empty((await XemAsync($"tuNgay={HomNay.AddDays(2):yyyy-MM-dd}")).Data);
        Assert.Empty((await XemAsync($"denNgay={HomNay.AddDays(-3650):yyyy-MM-dd}")).Data);
    }

    [Fact]
    public async Task NK14_DenNgayBaoGomCaNgayCuoi()
    {
        await LeTanTaoKhachAsync("0397000007");
        var kq = await XemAsync($"denNgay={HomNay:yyyy-MM-dd}&taiKhoan=letan&pageSize=100");
        Assert.Contains(kq.Data, d => d.ThoiGian.Date == DateTime.Today);
    }


    [Fact]
    public async Task NK15_TuNgayLonHonDenNgay_400()
    {
        await DangNhapCacVaiTroAsync();
        var response = await GuiAsync(HttpMethod.Get, $"{Url}?tuNgay=2026-12-31&denNgay=2026-01-01", AuthQuanLy);
        var loi = await DocLoiAsync(response, HttpStatusCode.BadRequest, "KHOANG_NGAY_KHONG_HOP_LE");
        Assert.Equal("tuNgay", loi.Error.Field);
    }

    [Theory]
    [InlineData("ketQua=XYZ")]
    [InlineData("ketQua=1")]
    public async Task NK16_KetQuaKhongHopLe_400(string query)
    {
        await DangNhapCacVaiTroAsync();
        var response = await GuiAsync(HttpMethod.Get, $"{Url}?{query}", AuthQuanLy);
        await DocLoiAsync(response, HttpStatusCode.BadRequest, "GIA_TRI_KHONG_HOP_LE");
    }

    [Fact]
    public async Task NK17_NgayDinhDangSai_400()
    {
        await DangNhapCacVaiTroAsync();
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(HttpMethod.Get, $"{Url}?tuNgay=khong-phai-ngay", AuthQuanLy));
    }


    [Fact]
    public async Task NK18_PhanTrang_HaiTrangKhongTrungNhau()
    {
        await LeTanTaoKhachAsync("0397000008");
        var t1 = await XemAsync("page=1&pageSize=3");
        var t2 = await XemAsync("page=2&pageSize=3");
        Assert.Equal(3, t1.Data.Count);
        Assert.NotEmpty(t2.Data);
        Assert.Empty(t1.Data.Select(d => d.MaNhatKy).Intersect(t2.Data.Select(d => d.MaNhatKy)));
        Assert.Equal((int)Math.Ceiling(t1.Meta.TotalItems / 3.0), t1.Meta.TotalPages);
    }

    [Fact]
    public async Task NK19_TrangVuotQuaCuoi_TraDanhSachRong_VanGiuTongSo()
    {
        await DangNhapCacVaiTroAsync();
        var kq = await XemAsync("page=99999&pageSize=10");
        Assert.Empty(kq.Data);
        Assert.True(kq.Meta.TotalItems > 0);
    }

    [Theory]
    [InlineData("page=0&pageSize=5", 1, 5)]
    [InlineData("page=-3&pageSize=5", 1, 5)]
    [InlineData("pageSize=0", 1, 1)]
    [InlineData("pageSize=100000", 1, 200)]
    public async Task NK20_PageVaPageSizeNgoaiBien_DuocKepVeBienHopLe(string query, int trangMong, int coMong)
    {
        await DangNhapCacVaiTroAsync();
        var kq = await XemAsync(query);
        Assert.Equal(trangMong, kq.Meta.Page);
        Assert.Equal(coMong, kq.Meta.PageSize);
        Assert.True(kq.Data.Count <= coMong);
    }


    [Fact]
    public async Task NK21_QuyenXemNhatKy_ChiMacDinhChoQuanLy()
    {
        await DangNhapCacVaiTroAsync();
        var response = await GuiAsync(HttpMethod.Get, "/api/v1/roles", AuthQuanLy);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(raw);
        var gap = new List<string>();
        foreach (var vt in doc.RootElement.GetProperty("data").EnumerateArray())
        {
            var ten = vt.GetProperty("tenVaiTro").GetString()!;
            var coQuyen = vt.GetRawText().Contains("XEM_NHAT_KY");
            if (ten == "QUAN_LY") Assert.True(coQuyen, "QUAN_LY phải có XEM_NHAT_KY");
            if (ten == "LE_TAN") Assert.False(coQuyen, "LE_TAN không được có XEM_NHAT_KY");
            gap.Add(ten);
        }
        Assert.Equal(new[] { "KHACH_HANG", "LE_TAN", "QUAN_LY" }, gap.Where(x => x is "KHACH_HANG" or "LE_TAN" or "QUAN_LY").OrderBy(x => x));
        Assert.DoesNotContain("KE_TOAN", gap);
    }

    [Fact]
    public async Task NK22_DanhMucQuyenCoXemNhatKy_VaMucNhayCam()
    {
        await DangNhapCacVaiTroAsync();
        var response = await GuiAsync(HttpMethod.Get, "/api/v1/permissions", AuthQuanLy);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(raw);
        var quyen = doc.RootElement.GetProperty("data").EnumerateArray().ToList();
        Assert.Equal(15, quyen.Count);
        var nk = quyen.Single(q => q.GetProperty("tenQuyen").GetString() == "XEM_NHAT_KY");
        Assert.NotEqual("THUONG", nk.GetProperty("mucNhayCam").GetString());
    }

    [Fact]
    public async Task NK23_VaiTroRiengDuocCapQuyen_XemNhatKyNgay_BoQuyenThiBi403()
    {
        await DangNhapCacVaiTroAsync();
        var dsQuyen = await GuiAsync(HttpMethod.Get, "/api/v1/permissions", AuthQuanLy);
        using var doc = JsonDocument.Parse(await dsQuyen.Content.ReadAsStringAsync());
        var maNhatKy = doc.RootElement.GetProperty("data").EnumerateArray()
            .Single(q => q.GetProperty("tenQuyen").GetString() == "XEM_NHAT_KY").GetProperty("maQuyen").GetInt32();
        var maNhanVien = "NV05";

        var tao = await GuiAsync(HttpMethod.Post, "/api/v1/roles", AuthQuanLy,
            new { tenVaiTro = "VT_NHAT_KY_THU", moTa = "Test xem nhật ký", maQuyen = new[] { maNhatKy }, lyDo = "Test cấp quyền xem nhật ký" });
        var raw = await tao.Content.ReadAsStringAsync();
        Assert.True(tao.StatusCode == HttpStatusCode.Created, $"{(int)tao.StatusCode} {raw}");
        var maVaiTro = JsonDocument.Parse(raw).RootElement.GetProperty("data").GetProperty("maVaiTro").GetInt32();
        var leTanVaiTro = (await GuiAsync(HttpMethod.Get, "/api/v1/roles", AuthQuanLy)).Content.ReadAsStringAsync().Result;
        var maLeTan = JsonDocument.Parse(leTanVaiTro).RootElement.GetProperty("data").EnumerateArray()
            .Single(v => v.GetProperty("tenVaiTro").GetString() == "LE_TAN").GetProperty("maVaiTro").GetInt32();
        try
        {
            var doi = await GuiAsync(HttpMethod.Put, $"/api/v1/employees/{maNhanVien}/roles", AuthQuanLy, new { maVaiTro });
            Assert.Equal(HttpStatusCode.OK, doi.StatusCode);
            var token = await DangNhapAsync("letan2");
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(HttpMethod.Get, Url, token));
        }
        finally
        {
            var khoiPhuc = await GuiAsync(HttpMethod.Put, $"/api/v1/employees/{maNhanVien}/roles", AuthQuanLy, new { maVaiTro = maLeTan });
            Assert.Equal(HttpStatusCode.OK, khoiPhuc.StatusCode);
        }
        var tokenSau = await DangNhapAsync("letan2");
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(HttpMethod.Get, Url, tokenSau));
    }


    [Fact]
    public async Task NK24_KhongTraDiaChiIP_VaChiTietDeDocKhongConKhoaKyThuat()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("NK Dễ đọc", 500_000m, "9381", "9382");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0397381001");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(80), HomNay.AddDays(82));
        var sua = await GuiAsync(HttpMethod.Put, $"/api/v1/bookings/{phieu.MaPhieuDat}", AuthLeTan, new { ngayDonDuKien = HomNay.AddDays(81), ngayTraDuKien = HomNay.AddDays(82), lyDo = "Khách rút còn 1 đêm" });
        Assert.Equal(HttpStatusCode.OK, sua.StatusCode);

        var raw = await (await GuiAsync(HttpMethod.Get, $"{Url}?q={phieu.MaPhieuDat}&pageSize=50", AuthQuanLy)).Content.ReadAsStringAsync();
        Assert.DoesNotContain("diaChiIP", raw, StringComparison.OrdinalIgnoreCase);

        var dong = (await XemAsync($"q={phieu.MaPhieuDat}&pageSize=50")).Data.Single(x => x.HanhDong == "SUA_DAT_PHONG");
        Assert.Contains("tongMoi=", dong.ChiTiet);
        var deDoc = dong.ChiTietDeDoc!;
        Assert.Contains("Ngày mới: ", deDoc);
        Assert.Contains($"{HomNay.AddDays(81):dd/MM/yyyy} → {HomNay.AddDays(82):dd/MM/yyyy}", deDoc);
        Assert.Contains("Tổng tiền mới: 500.000đ", deDoc);
        Assert.Contains("Lý do: Khách rút còn 1 đêm", deDoc);
        Assert.DoesNotContain("=", deDoc);
        Assert.NotEmpty(phongs);
    }

    [Fact]
    public async Task NK25_XemTruocThanhCong_KhongGhiNhatKy_ThatBaiThiGhiKemLyDo()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, _) = await TaoLoaiPhongGiaAsync("NK Xem trước", 500_000m, "9383");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0397381002");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(84), HomNay.AddDays(86));
        var xem = await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/preview-update", AuthLeTan, new { ngayTraDuKien = HomNay.AddDays(87) });
        Assert.Equal(HttpStatusCode.OK, xem.StatusCode);
        Assert.DoesNotContain((await XemAsync($"q={phieu.MaPhieuDat}&pageSize=50")).Data, x => x.HanhDong.Contains("preview-update"));

        var loi = await GuiAsync(HttpMethod.Post, $"/api/v1/bookings/{phieu.MaPhieuDat}/preview-update", AuthLeTan, new { });
        Assert.Equal(HttpStatusCode.BadRequest, loi.StatusCode);
        var dong = (await XemAsync($"taiKhoan=letan&ketQua=THAT_BAI&q={phieu.MaPhieuDat}&pageSize=20")).Data.First();
        Assert.Equal("Xem trước thay đổi phiếu đặt phòng", dong.MoTaHanhDong);
        Assert.Equal(phieu.MaPhieuDat, dong.DoiTuongTacDong);
        Assert.Contains("Dữ liệu gửi lên chưa hợp lệ", dong.ChiTietDeDoc);
        Assert.Contains("không thay đổi so với phiếu hiện tại", dong.ChiTietDeDoc);
    }

    [Fact]
    public async Task NK26_XemTruocSuaPhieu_KhongLuuGi_RoiSuaThatVanThanhCong()
    {
        await DangNhapCacVaiTroAsync();
        var (maLoai, phongs) = await TaoLoaiPhongGiaAsync("NK Hồi quy xem trước", 500_000m, "9384", "9385");
        var maKhach = await TaoKhachAsync(AuthLeTan, "0397381003");
        var phieu = await TaoPhieuDatAsync(AuthLeTan, maKhach, maLoai, 1, HomNay.AddDays(90), HomNay.AddDays(92));
        var phongCu = phieu.PhongDaGiu.Single().MaPhong;
        var phongMoi = phongs.Single(x => x != phongCu);
        var url = $"/api/v1/bookings/{phieu.MaPhieuDat}";
        var body = new { ngayDonDuKien = HomNay.AddDays(91), ngayTraDuKien = HomNay.AddDays(92), doiPhong = new[] { new { maPhongCu = phongCu, maPhongMoi = phongMoi } }, lyDo = "Đổi ngày và phòng" };

        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await GuiAsync(HttpMethod.Post, $"{url}/preview-update", AuthLeTan, body)).StatusCode);
            var truoc = await LayAsync<BookingDto>(url, AuthLeTan);
            Assert.Equal(HomNay.AddDays(90), truoc.NgayDonDuKien);
            Assert.Equal(phongCu, truoc.PhongDaGiu.Single().MaPhong);
        }
        Assert.Equal(HttpStatusCode.OK, (await GuiAsync(HttpMethod.Put, url, AuthLeTan, body)).StatusCode);
        var sau = await LayAsync<BookingDto>(url, AuthLeTan);
        Assert.Equal(HomNay.AddDays(91), sau.NgayDonDuKien);
        Assert.Equal(phongMoi, sau.PhongDaGiu.Single().MaPhong);
    }
}
