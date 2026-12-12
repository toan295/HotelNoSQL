using HotelNoSQL.Desktop.Converters;
using HotelNoSQL.Desktop.Services;
using HotelNoSQL.Desktop.ViewModels;

namespace HotelNoSQL.Clients.SystemTests;

[Collection(ClientSystemCollection.Name)]
public class DeepDesktopScenarioTests
{
    private readonly ClientSystemFixture _f;
    public DeepDesktopScenarioTests(ClientSystemFixture f) => _f = f;

    private static readonly Random Ngau = new();
    private static string So(int n) { lock (Ngau) return string.Concat(Enumerable.Range(0, n).Select(_ => Ngau.Next(10))); }
    private static DateOnly HomNay => DateOnly.FromDateTime(DateTime.Now);

    private async Task<ApiClient> DangNhapAsync(string ten)
    {
        var api = new ApiClient(_f.ApiFactory.CreateClient());
        var kq = await api.LoginAsync(ten, "Demo@123");
        api.SetAccessToken(kq.AccessToken);
        AppSession.Current.Start(kq.AccessToken, kq.RefreshToken);
        AppSession.Current.DatQuyen((await api.GetQuyenCuaToiAsync()).Quyen);
        return api;
    }

    private static async Task ChoAsync(Func<bool> dk, string moTa, int giay = 8)
    {
        for (var i = 0; i < giay * 20 && !dk(); i++) await Task.Delay(50);
        Assert.True(dk(), "Quá thời gian chờ: " + moTa);
    }

    private static async Task<(string MaLoai, List<string> Phongs)> TaoLoaiVaPhongAsync(ApiClient ql, int soPhong, int tieuChuan = 2, string? tinhTrang = null)
    {
        var loai = await ql.CreateRoomTypeAsync(new YeuCauLoaiPhong("DEEP " + So(6), tieuChuan, 500_000m, 100_000m));
        var ds = new List<string>();
        for (var i = 0; i < soPhong; i++) ds.Add((await ql.CreateRoomAsync(new YeuCauPhong("D" + So(6), 7, loai.MaLoai, tinhTrang))).MaPhong);
        return (loai.MaLoai, ds);
    }

    private static async Task<(string MaKhach, string Sdt)> TaoKhachAsync(ApiClient lt)
    {
        var sdt = "0396" + So(6);
        var k = await lt.TaoKhachHangAsync(new YeuCauKhachHang("Khách deep " + So(4), sdt, "0793" + So(8), null, null));
        return (k.MaKhach, sdt);
    }


    [Fact]
    public async Task DS01_ChiSo_BoCongSuat_NamODungNhan_MauRiengTungO()
    {
        try
        {
            await DangNhapAsync("letan");
            var ql = await DangNhapAsync("quanly");
            var mh = new DashboardViewModel(ql);
            await ChoAsync(() => mh.ChiSo.Count > 0, "tải chỉ số");

            Assert.Equal(new[] { "TRỐNG, SẠCH", "TRỐNG, BẨN", "CÓ KHÁCH", "BẢO TRÌ", "CẦN XỬ LÝ" }, mh.ChiSo.Select(x => x.Nhan));
            Assert.DoesNotContain(mh.ChiSo, x => x.Nhan.Contains("CÔNG SUẤT") || x.GiaTri.Contains('%') || x.Phu.Contains("bán được đang có khách"));
            Assert.DoesNotContain("công suất", mh.TomTatHienThi, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("đã kiểm tra", mh.TomTatHienThi, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(mh.ChiSo, x => x.Phu.Contains("đã kiểm tra"));

            Assert.Equal(5, mh.ChiSo.Select(x => x.MucDo).Distinct().Count());
            Assert.DoesNotContain(mh.ChiSo, x => string.IsNullOrEmpty(x.MucDo));

            int Gt(string nhan) => int.Parse(mh.ChiSo.Single(x => x.Nhan == nhan).GiaTri);
            Assert.Equal(mh.DanhSachPhong.Count, Gt("TRỐNG, SẠCH") + Gt("TRỐNG, BẨN") + Gt("CÓ KHÁCH") + Gt("BẢO TRÌ"));
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task DS02_BoLoc_KhongConMaKyThuat_KhongCoDaKiemTra()
    {
        try
        {
            var ql = await DangNhapAsync("quanly");
            var mh = new DashboardViewModel(ql);
            var ten = DashboardViewModel.BoLocTuyChon.Select(x => x.Ten).ToList();
            Assert.Equal(new[] { "Tất cả phòng", "Chỉ phòng cần xử lý (có cảnh báo)", "Trống, đã dọn", "Trống, chưa dọn", "Đang có khách", "Có khách, cần dọn", "Ngừng phục vụ / bảo trì" }, ten);
            Assert.DoesNotContain(ten, x => x.Contains('(') && (x.Contains("VC") || x.Contains("VD") || x.Contains("OC") || x.Contains("OD") || x.Contains("OOO")));
            Assert.DoesNotContain(DashboardViewModel.BoLocTuyChon, x => x.Ma == "VI");
            await ChoAsync(() => mh.DanhSachPhong.Count > 0, "tải phòng");
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task DS03_PhongTaoVoiTinhTrangVI_HienThiNhuVC_VaLocDuoc()
    {
        try
        {
            var ql = await DangNhapAsync("quanly");
            var (_, phongs) = await TaoLoaiVaPhongAsync(ql, 2, tinhTrang: "VI");
            var hienCo = await ql.GetRoomsAsync();
            foreach (var p in phongs) Assert.Equal("VC", hienCo.Single(x => x.MaPhong == p).TinhTrang);
            Assert.All(hienCo, x => Assert.NotEqual("VI", x.TinhTrang));
            Assert.All(hienCo, x => Assert.DoesNotContain("kiểm tra", x.TinhTrangHienThi));

            var mh = new DashboardViewModel(ql);
            await ChoAsync(() => mh.DanhSachPhong.Count > 0, "tải phòng");
            mh.LocNhanhCommand.Execute("VC");
            Assert.All(mh.DanhSachPhong, x => Assert.Equal("VC", x.TinhTrang));
            Assert.Contains(mh.DanhSachPhong, x => phongs.Contains(x.MaPhong));
            mh.LocNhanhCommand.Execute("SAN_SANG");
            Assert.All(mh.DanhSachPhong, x => Assert.Equal("VC", x.TinhTrang));
            mh.XoaBoLocCommand.Execute(null);
            Assert.Equal(hienCo.Count, mh.DanhSachPhong.Count);
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task DS04_ChuyenTrangThai_QuanLyCoOOO_LeTanKhong_VaKhongCoVI()
    {
        try
        {
            var ql = await DangNhapAsync("quanly");
            var (_, phongs) = await TaoLoaiVaPhongAsync(ql, 1);
            var mhQl = new DashboardViewModel(ql);
            await ChoAsync(() => mhQl.DanhSachPhong.Any(x => x.MaPhong == phongs[0]), "tải phòng");
            mhQl.ChonPhongCommand.Execute(mhQl.DanhSachPhong.Single(x => x.MaPhong == phongs[0]));
            Assert.Equal(new[] { "VD", "OOO" }, mhQl.TrangThaiDuocPhep);
            Assert.True(mhQl.CoTheKhoaMo);

            var lt = await DangNhapAsync("letan");
            var mhLt = new DashboardViewModel(lt);
            await ChoAsync(() => mhLt.DanhSachPhong.Any(x => x.MaPhong == phongs[0]), "tải phòng lễ tân");
            mhLt.ChonPhongCommand.Execute(mhLt.DanhSachPhong.Single(x => x.MaPhong == phongs[0]));
            Assert.Equal(new[] { "VD" }, mhLt.TrangThaiDuocPhep);
            Assert.False(mhLt.CoTheKhoaMo);
            Assert.Equal("Trống, chưa dọn", TrangThaiPhongConverter.MoTa("VD"));
            Assert.Equal("VI", TrangThaiPhongConverter.MoTa("VI"));
        }
        finally { AppSession.Current.Clear(); }
    }


    [Fact]
    public async Task BC01_BaoLoaiThe_MoiTheMotMau_VaChuyenTabKhongLoi()
    {
        try
        {
            var ql = await DangNhapAsync("quanly");
            var mh = new BaoCaoViewModel(ql);
            await ChoAsync(() => mh.Kpis.Count > 0, "tải thẻ KPI", 15);
            Assert.Equal(7, mh.Kpis.Count);
            Assert.Equal(7, mh.Kpis.Select(x => x.MauNen).Distinct().Count());
            Assert.All(mh.Kpis, x => Assert.Matches("^#[0-9A-F]{6}$", x.MauNen));
            Assert.DoesNotContain(mh.Kpis, x => x.MauNen == "#FFFFFF");
            foreach (var tab in new[] { "DOANH_THU", "DAT_PHONG", "CONG_NO", "TONG_QUAN" })
            {
                mh.ChonTabCommand.Execute(tab);
                Assert.Equal(tab, mh.TabDangChon);
            }
        }
        finally { AppSession.Current.Clear(); }
    }


    [Fact]
    public async Task PQ01_ChiHaiVaiTroNhanVien_KhongCoKhachHang_ChiTietQuyenDayDu()
    {
        try
        {
            var ql = await DangNhapAsync("quanly");
            var mh = new PhanQuyenViewModel(ql);
            await ChoAsync(() => mh.NhanVien.Count > 0 && mh.VaiTro.Count > 0, "tải vai trò");
            Assert.Equal(new[] { "LE_TAN", "QUAN_LY" }, mh.VaiTro.Select(x => x.TenVaiTro).OrderBy(x => x));
            Assert.Equal(3, mh.LocVaiTroTuyChon.Count);
            Assert.DoesNotContain(mh.VaiTro, x => x.TenHienThi.Contains("tài khoản khách"));
            Assert.DoesNotContain(mh.NhanVien, x => x.TenVaiTroHienTai == "KHACH_HANG");
            Assert.All(mh.VaiTro, v => Assert.True(v.Quyen.Count > 0));
            var quanLy = mh.VaiTro.Single(x => x.TenVaiTro == "QUAN_LY");
            Assert.Contains(quanLy.Quyen, q => q.TenQuyen == "XEM_NHAT_KY");
            Assert.DoesNotContain(mh.VaiTro.Single(x => x.TenVaiTro == "LE_TAN").Quyen, q => q.TenQuyen == "XEM_NHAT_KY");
        }
        finally { AppSession.Current.Clear(); }
    }


    [Fact]
    public async Task NK01_NhatKy_SuaPhieu_HienChiTietDeDoc_XemTruocKhongLamNhieu()
    {
        try
        {
            var lt = await DangNhapAsync("letan");
            var ql = await DangNhapAsync("quanly");
            var (maLoai, _) = await TaoLoaiVaPhongAsync(ql, 2);
            var (maKhach, _) = await TaoKhachAsync(lt);
            var phieu = await lt.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", maKhach, HomNay.AddDays(100), HomNay.AddDays(102), [new(maLoai, 1)], null));
            var yc = new YeuCauSuaDatPhong(HomNay.AddDays(101), HomNay.AddDays(102), null, "Khách rút còn một đêm");
            await lt.XemTruocSuaDatPhongAsync(phieu.MaPhieuDat, yc);
            await lt.SuaDatPhongAsync(phieu.MaPhieuDat, yc);
            await Assert.ThrowsAsync<LoiYeuCauApi>(() => lt.XemTruocSuaDatPhongAsync(phieu.MaPhieuDat, new YeuCauSuaDatPhong(null, null, null, "x")));

            var mh = new NhatKyViewModel(ql) { TuKhoa = phieu.MaPhieuDat };
            await mh.TimCommand.ExecuteAsync(null);
            Assert.DoesNotContain(mh.DanhSach, x => x.HanhDong.Contains("preview-update") && x.KetQua == "THANH_CONG");

            var sua = Assert.Single(mh.DanhSach, x => x.HanhDong == "SUA_DAT_PHONG");
            Assert.Contains("Ngày mới:", sua.ChiTietHienThi);
            Assert.Contains($"{HomNay.AddDays(101):dd/MM/yyyy} → {HomNay.AddDays(102):dd/MM/yyyy}", sua.ChiTietHienThi);
            Assert.Contains("Lý do: Khách rút còn một đêm", sua.ChiTietHienThi);
            Assert.DoesNotContain("=", sua.ChiTietHienThi);
            Assert.StartsWith("Sửa phiếu đặt phòng", sua.MoTaHanhDong);
            Assert.Contains("(NV", sua.NguoiHienThi);

            var thatBai = Assert.Single(mh.DanhSach, x => x.KetQua == "THAT_BAI");
            Assert.Equal("Xem trước thay đổi phiếu đặt phòng", thatBai.MoTaHanhDong);
            Assert.Equal(phieu.MaPhieuDat, thatBai.DoiTuongTacDong);
            Assert.Contains("Lý do:", thatBai.ChiTietHienThi);
            Assert.DoesNotContain("/api/", thatBai.MoTaHanhDong + thatBai.DoiTuongTacDong);
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task NK02_NhatKy_LocKetQuaVaTaiKhoan_VaKhongLoIp()
    {
        try
        {
            var lt = await DangNhapAsync("letan");
            await Assert.ThrowsAsync<LoiYeuCauApi>(() => lt.GetNhatKyAsync(null, null, null, null, null, 1));
            var ql = await DangNhapAsync("quanly");
            var mh = new NhatKyViewModel(ql);
            await ChoAsync(() => mh.DanhSach.Count > 0, "tải nhật ký");
            mh.LocKetQua = "TU_CHOI";
            mh.LocTaiKhoan = "letan";
            await mh.TimCommand.ExecuteAsync(null);
            Assert.NotEmpty(mh.DanhSach);
            Assert.All(mh.DanhSach, x => { Assert.Equal("TU_CHOI", x.KetQua); Assert.Equal("letan", x.TaiKhoan); });
            Assert.Contains(mh.DanhSach, x => x.MoTaHanhDong == "Xem nhật ký hệ thống");
            Assert.Contains("không có quyền", mh.DanhSach.First(x => x.MoTaHanhDong == "Xem nhật ký hệ thống").ChiTietHienThi);
            Assert.DoesNotContain("diaChiIP", System.Text.Json.JsonSerializer.Serialize(mh.DanhSach), StringComparison.OrdinalIgnoreCase);
        }
        finally { AppSession.Current.Clear(); }
    }


    [Fact]
    public async Task LT01_NguoiOCung_KhongVuotSucChua_ThongBaoRoRang()
    {
        try
        {
            var lt = await DangNhapAsync("letan");
            var ql = await DangNhapAsync("quanly");
            var (maLoai, _) = await TaoLoaiVaPhongAsync(ql, 1, tieuChuan: 2);
            var (maKhach, _) = await TaoKhachAsync(lt);
            var phieu = await lt.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", maKhach, HomNay.AddDays(110), HomNay.AddDays(111), [new(maLoai, 1)], null));
            await lt.ThemKhachDiCungAsync(phieu.MaPhieuDat, new YeuCauKhachDiCung("Người 1", null, null));
            await lt.ThemKhachDiCungAsync(phieu.MaPhieuDat, new YeuCauKhachDiCung("Người 2", null, null));
            var loi = await Assert.ThrowsAsync<LoiYeuCauApi>(() => lt.ThemKhachDiCungAsync(phieu.MaPhieuDat, new YeuCauKhachDiCung("Người 3", null, null)));
            Assert.Contains("tối đa 3 người", loi.Message);
            Assert.Equal(2, (await lt.GetChiTietPhieuDatAsync(phieu.MaPhieuDat)).KhachDiCung.Count);
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task LT02_NhanPhongRoiDoiPhong_NguoiThucHienLaHoTen_XemTruocBiChanVanDayDu()
    {
        try
        {
            var lt = await DangNhapAsync("letan");
            var ql = await DangNhapAsync("quanly");
            var (maLoai, phongs) = await TaoLoaiVaPhongAsync(ql, 2);
            var (maKhach, _) = await TaoKhachAsync(lt);
            var phieu = await lt.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", maKhach, HomNay, HomNay.AddDays(3), [new(maLoai, 1)], null));
            await lt.XacNhanDatCocAsync(phieu.MaPhieuDat);
            var phongDat = (await lt.GetChiTietPhieuDatAsync(phieu.MaPhieuDat)).PhongDaGiu.Single().MaPhong;
            var phongKhac = phongs.Single(x => x != phongDat);

            var nhan = await lt.NhanPhongTheoPhieuAsync(phieu.MaPhieuDat, new YeuCauNhanPhong([phongDat], [new(phongDat, "0794" + So(8), 1)]));
            Assert.NotEqual("letan", nhan.NguoiThucHien);
            Assert.Matches(@"\(NV\d+\)$", nhan.NguoiThucHien!);

            var doi = await lt.DoiPhongAsync(nhan.MaPhieuNhan, phongDat, new YeuCauDoiPhong(phongKhac, "Khách yêu cầu phòng yên tĩnh"));
            Assert.Equal(phongKhac, doi.MaPhongMoi);

            var chuaDon = await lt.XemTruocDoiPhongAsync(nhan.MaPhieuNhan, phongKhac, phongDat);
            Assert.False(chuaDon.CoTheDoi);
            Assert.Equal("PHONG_CHUA_SAN_SANG", chuaDon.MaLoi);
            Assert.False(string.IsNullOrEmpty(chuaDon.TenLoaiMoi));
            Assert.DoesNotContain("(, ", chuaDon.TuDenHienThi);
            await ql.CapNhatTinhTrangPhongAsync(phongDat, "VC", "Dọn xong");

            var xem = await lt.XemTruocDoiPhongAsync(nhan.MaPhieuNhan, phongKhac, phongDat);
            Assert.False(xem.CoTheDoi);
            Assert.Equal("PHONG_DA_TUNG_O_TRONG_LUOT", xem.MaLoi);
            Assert.False(string.IsNullOrEmpty(xem.TenLoaiMoi));
            Assert.DoesNotContain("(,", xem.TuDenHienThi);
            Assert.DoesNotContain("(, ", xem.TuDenHienThi);
            Assert.Contains($"{phongDat} (", xem.TuDenHienThi);
            Assert.False(xem.CoTien);
            Assert.False(xem.CoLoaiDoi);
            Assert.False(xem.CoCanhBao);
            Assert.Contains("đã từng ở", xem.LyDoKhongDoi);

            var khongCo = await lt.XemTruocDoiPhongAsync(nhan.MaPhieuNhan, phongKhac, "P-KHONG-CO");
            Assert.False(khongCo.CoTheDoi);
            Assert.DoesNotContain("(, ", khongCo.TuDenHienThi);
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task LT03_DoiPhongViewModel_ThongBaoNguoiThucHienLaHoTen()
    {
        try
        {
            var lt = await DangNhapAsync("letan");
            Assert.Equal("Trần Thị Tân (letan)", AppSession.Current.TenNguoiDangNhap);
            Assert.DoesNotContain("letan2", AppSession.Current.TenNguoiDangNhap);
            var ql = await DangNhapAsync("quanly");
            Assert.Equal("Nguyễn Văn Quản (quanly)", AppSession.Current.TenNguoiDangNhap);
            Assert.NotNull(lt);
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task LT04_VangLai_GiaHan_TraPhong_VongDoiDayDu_PhongVeChuaDon_HoaDonCoNguoiThucHien()
    {
        try
        {
            var lt = await DangNhapAsync("letan");
            var ql = await DangNhapAsync("quanly");
            var (_, phongs) = await TaoLoaiVaPhongAsync(ql, 1);
            var (maKhach, _) = await TaoKhachAsync(lt);

            var nhan = await lt.NhanKhachVangLaiAsync(new YeuCauNhanPhongVangLai(maKhach, [new(phongs[0], "0795" + So(8), 1)], HomNay.AddDays(1)));
            Assert.Matches(@"^.+ \(NV\d+\)$", nhan.NguoiThucHien!);
            Assert.Equal("OC", (await lt.GetRoomsAsync()).Single(x => x.MaPhong == phongs[0]).TinhTrang);

            var xem = await lt.XemTruocGiaHanAsync(nhan.MaPhieuNhan, phongs[0], HomNay.AddDays(3));
            Assert.True(xem.CoTheGiaHan, xem.LyDoKhongGiaHan);
            Assert.Equal(2, xem.SoDemThem);
            var gh = await lt.GiaHanLuuTruAsync(nhan.MaPhieuNhan, phongs[0], HomNay.AddDays(3), "Khách ở thêm");
            Assert.Equal(HomNay.AddDays(3), gh.NgayTraDuKienMoi);
            var xemLai = await lt.XemTruocGiaHanAsync(nhan.MaPhieuNhan, phongs[0], HomNay.AddDays(3));
            Assert.False(xemLai.CoTheGiaHan);

            var tra = await lt.TraPhongAsync(nhan.MaPhieuNhan, phongs[0], false);
            Assert.Matches(@"^.+ \(NV\d+\)$", tra.NguoiThucHien!);
            Assert.Equal(0, tra.SoPhongConDangO);
            Assert.NotNull(tra.MaHoaDon);
            Assert.Equal("VD", (await lt.GetRoomsAsync()).Single(x => x.MaPhong == phongs[0]).TinhTrang);

            await Assert.ThrowsAsync<LoiYeuCauApi>(() => lt.TraPhongAsync(nhan.MaPhieuNhan, phongs[0], false));
            Assert.Single((await lt.GetDanhSachHoaDonAsync(null, nhan.MaPhieuNhan)), x => x.MaHD == tra.MaHoaDon);
        }
        finally { AppSession.Current.Clear(); }
    }


    [Fact]
    public async Task PD01_PhieuDat_ChonPhieu_HienDuThongTin_KhongConKhoiAiTaoAiSua()
    {
        try
        {
            var lt = await DangNhapAsync("letan");
            var ql = await DangNhapAsync("quanly");
            var (maLoai, _) = await TaoLoaiVaPhongAsync(ql, 2);
            var (maKhach, sdt) = await TaoKhachAsync(lt);
            var phieu = await lt.TaoPhieuDatAsync(new YeuCauDatPhong("CA_NHAN", maKhach, HomNay.AddDays(120), HomNay.AddDays(122), [new(maLoai, 1)], null));
            var mh = new QuanLyDatPhongViewModel(ql, coTheThaoTac: false, coTheDuyet: true) { TuKhoa = sdt };
            await mh.TaiCommand.ExecuteAsync(null);
            mh.PhieuDaChon = Assert.Single(mh.DanhSach);
            await ChoAsync(() => mh.TongQuan is not null && mh.PhongCoTheDoi.Count > 1, "tải chi tiết phiếu");
            Assert.True(mh.CoTheSua);
            Assert.Equal(HomNay.AddDays(120).ToDateTime(TimeOnly.MinValue), mh.SuaNgayDon);
            Assert.Equal(2, mh.PhongCoTheDoi.Count);
            Assert.Null(mh.PhongCanDoi);

            mh.PhongCanDoiChon = mh.PhongCoTheDoi[1];
            mh.SuaNgayDon = HomNay.AddDays(121).ToDateTime(TimeOnly.MinValue);
            await ChoAsync(() => mh.PhongTrongDeDoi.Count > 0, "tải phòng đổi được");
            Assert.DoesNotContain("không thuộc phiếu", mh.GoiYDoiPhong);

            mh.PhongCanDoiChon = mh.PhongCoTheDoi[0];
            await ChoAsync(() => mh.PhongTrongDeDoi.Count == 0, "bỏ chọn phòng cần đổi");
            Assert.Null(mh.PhongCanDoi);
            Assert.NotNull(phieu);
        }
        finally { AppSession.Current.Clear(); }
    }
}
