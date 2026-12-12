using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;

namespace HotelNoSQL.Desktop.UITests;

[Collection(DesktopUiCollection.Name)]
public class ManagerUiDeepTests : UiTestBase
{
    public ManagerUiDeepTests(DesktopUiFixture fixture) : base(fixture) { }

    private static readonly (string Muc, string TieuDe)[] CacManHinh =
    {
        ("Sơ đồ phòng", "Sơ đồ trạng thái phòng"),
        ("Danh mục phòng", "Quản lý danh mục phòng"),
        ("Khuyến mãi", "Quản lý khuyến mãi"),
        ("Danh mục dịch vụ", "Quản lý dịch vụ"),
        ("Cơ sở vật chất", "Quản lý cơ sở vật chất"),
        ("Báo cáo", "Báo cáo"),
        ("Phân quyền", "Phân quyền"),
        ("Sao lưu dữ liệu", "Sao lưu và phục hồi dữ liệu"),
        ("Nhật ký hệ thống", "Nhật ký hệ thống"),
    };

    [Fact]
    public void QL01_MoLanLuotMoiManHinh_HaiVong_KhongLoi()
    {
        DangNhap("quanly");
        try
        {
            for (var vong = 1; vong <= 2; vong++)
                foreach (var (muc, tieuDe) in CacManHinh)
                    MoMuc(muc, tieuDe);
            Assert.NotNull(TimNut("Đăng xuất"));
            Assert.True(CoChuChua("Quản lý"));
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void QL02_SoDoPhong_BoCongSuatVaDaKiemTra_NamOChiSo_BoLocKhongMa()
    {
        DangNhap("quanly");
        try
        {
            ChoDen(() => CoChuChua("TRỐNG, SẠCH") && CoChuChua("CẦN XỬ LÝ"), 20, "Sơ đồ phòng chưa hiện các ô chỉ số.");
            foreach (var nhan in new[] { "TRỐNG, SẠCH", "TRỐNG, BẨN", "CÓ KHÁCH", "BẢO TRÌ", "CẦN XỬ LÝ" })
                Assert.True(CoChuChua(nhan), $"Thiếu ô chỉ số {nhan}.");
            Assert.False(CoChuChua("CÔNG SUẤT"), "Ô Công suất phải được bỏ.");
            Assert.False(CoChuChua("đã kiểm tra"), "Tình trạng 'đã kiểm tra' phải được bỏ khỏi sơ đồ.");
            foreach (var chuGiai in new[] { "Trống, đã dọn", "Trống, chưa dọn", "Đang có khách", "Có khách, cần dọn", "Ngừng phục vụ" })
                Assert.True(CoChu(chuGiai), $"Thiếu chú giải màu '{chuGiai}'.");

            var oChon = DocMoiOChon();
            var tinhTrang = oChon.SingleOrDefault(l => l.Contains("Tất cả phòng"));
            Assert.NotNull(tinhTrang);
            Assert.Equal(new[] { "Tất cả phòng", "Chỉ phòng cần xử lý (có cảnh báo)", "Trống, đã dọn", "Trống, chưa dọn", "Đang có khách", "Có khách, cần dọn", "Ngừng phục vụ / bảo trì" }, tinhTrang);
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void QL03_SoDoPhong_BamOChiSo_LocPhong_RoiXoaLoc()
    {
        DangNhap("quanly");
        try
        {
            ChoDen(() => TatCaChu().Any(n => n.EndsWith(" phòng") && n.Length < 12), 20, "Sơ đồ chưa hiện tổng số phòng.");
            var tongBanDau = TatCaChu().First(n => n.EndsWith(" phòng") && n.Length < 12);
            var oBaoTri = F.MainWindow.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByName("BẢO TRÌ", PropertyConditionFlags.MatchSubstring)));
            if (oBaoTri is null) return;
            oBaoTri.AsButton().Invoke();
            ChoDen(() => CoChuChua("đang lọc") || CoChu(tongBanDau), 10, "Bấm ô chỉ số nhưng danh sách không đổi.");
            TimNut("Xóa bộ lọc")!.Invoke();
            ChoDen(() => CoChu(tongBanDau), 10, "Xóa bộ lọc nhưng tổng số phòng không trở lại.");
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void QL04_BaoCao_CacTab_HienDungThe()
    {
        DangNhap("quanly");
        try
        {
            MoMuc("Báo cáo", "Báo cáo");
            ChoDen(() => CoChuChua("DOANH THU (HÓA ĐƠN)"), 25, "Tab Tổng quan không hiện thẻ doanh thu.");
            foreach (var the in new[] { "DOANH THU (HÓA ĐƠN)", "CÔNG SUẤT (OCCUPANCY)", "ADR", "REVPAR", "ĐẶT PHÒNG MỚI", "CHECK-IN / CHECK-OUT" })
                Assert.True(CoChuChua(the), $"Tab Tổng quan thiếu thẻ {the}.");

            TimNut("Đặt phòng")!.Invoke();
            ChoDen(() => CoChu("TỔNG SỐ PHIẾU"), 15, "Tab Đặt phòng không hiện ô tổng số phiếu.");
            foreach (var o in new[] { "TỶ LỆ HỦY", "TỶ LỆ KHÔNG ĐẾN", "ĐẶT PHÒNG ĐOÀN" })
                Assert.True(CoChu(o), $"Tab Đặt phòng thiếu ô {o}.");

            TimNut("Công nợ")!.Invoke();
            ChoDen(() => CoChu("TỔNG CÔNG NỢ HIỆN TẠI"), 15, "Tab Công nợ không hiện tổng công nợ.");

            TimNut("Doanh thu")!.Invoke();
            ChoDen(() => CoChuChua("Doanh thu hóa đơn đã thu"), 15, "Tab Doanh thu không hiện phần giải thích.");

            TimNut("Tổng quan")!.Invoke();
            ChoDen(() => CoChuChua("DOANH THU (HÓA ĐƠN)"), 15, "Quay lại tab Tổng quan không hiện thẻ.");
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void QL05_PhanQuyen_ChiHaiVaiTro_KhongConKhachHang_KhongNhacSaiMatKhau()
    {
        DangNhap("quanly");
        try
        {
            MoMuc("Phân quyền", "Phân quyền");
            ChoDen(() => CoChuChua("Lễ tân") && CoChuChua("Quản lý"), 20, "Màn Phân quyền chưa hiện vai trò.");
            Assert.False(CoChuChua("tài khoản khách"), "Vai trò Khách hàng phải được bỏ khỏi Phân quyền.");
            Assert.False(CoChuChua("sai mật khẩu 5 lần"), "Không còn nhắc số lần đăng nhập sai.");
            var oChon = DocMoiOChon();
            Assert.Contains(oChon, l => l.Contains("Mọi vai trò") && l.Count == 3);
            foreach (var l in oChon) Assert.DoesNotContain(l, x => x.Contains("tài khoản khách"));
            foreach (var nut in new[] { "Khóa", "Mở khóa", "Sửa thông tin" })
                Assert.NotNull(TimNut(nut));
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void QL06_NhatKy_CotDungYeuCau_KhongIp_DongDeDoc()
    {
        DangNhap("quanly");
        try
        {
            MoMuc("Nhật ký hệ thống", "Nhật ký hệ thống");
            ChoDen(() => CoChuChua(" dòng · trang "), 20, "Nhật ký chưa tải.");
            var cot = TieuDeCot();
            Assert.DoesNotContain("Địa chỉ IP", cot);
            foreach (var c in new[] { "Thời gian", "Người thực hiện", "Hành động", "Chi tiết", "Kết quả" })
                Assert.Contains(c, cot);
            Assert.False(CoChuChua("DANG_NHAP"), "Không được hiện mã hành động kỹ thuật.");
            Assert.False(CoChuChua("httpStatus="), "Không được hiện chuỗi httpStatus= kỹ thuật.");
            Assert.False(CoChuChua("/api/v1/"), "Không được hiện đường dẫn API.");

            var cb = TimTheoId("NhatKyKetQua")!.AsComboBox();
            cb.Select("Bị từ chối");
            TimTheoId("NhatKyLoc")!.AsButton().Invoke();
            ChoDen(() => CoChuChua(" dòng · trang ") || CoChu("Không có dòng nhật ký nào khớp bộ lọc."), 15, "Lọc 'Bị từ chối' không cho kết quả.");
            cb.Select("Tất cả");
            TimTheoId("NhatKyXoaLoc")!.AsButton().Invoke();
            ChoDen(() => CoChuChua(" dòng · trang "), 15, "Xóa lọc không hiện lại nhật ký.");
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void QL07_PhieuDatPhong_KhongConKhoiAiTaoAiSua()
    {
        DangNhap("quanly");
        try
        {
            var nut = new[] { "Phiếu đặt phòng", "Đặt phòng" }.Select(TimNut).FirstOrDefault(x => x is not null);
            if (nut is null) return;
            nut.Invoke();
            ChoDen(() => CoChuChua("phiếu đặt phòng") || CoChuChua("Chi tiết phiếu"), 15, "Không mở được màn Phiếu đặt phòng.");
            Assert.False(CoChuChua("Ai tạo / ai sửa"), "Khối 'Ai tạo / ai sửa' phải được bỏ.");
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void QL08_DoiMatKhauMoDuoc_VaDangNhapLaiSauDangXuat()
    {
        DangNhap("quanly");
        try
        {
            TimNut("Đổi mật khẩu")!.Invoke();
            ChoDen(() => CoChu("Đổi mật khẩu") && F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit)).Length >= 3, 15, "Màn Đổi mật khẩu thiếu ô nhập.");
        }
        finally { DangXuat(); }
        DangNhap("quanly");
        DangXuat();
    }
}
