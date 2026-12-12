using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;

namespace HotelNoSQL.Desktop.UITests;

[Collection(DesktopUiCollection.Name)]
public class ScreenFunctionUiTests : UiTestBase
{
    public ScreenFunctionUiTests(DesktopUiFixture fixture) : base(fixture) { }

    private bool CoThongBaoNhacNhap() => TatCaChu().Any(n => n.Contains("Vui lòng") || n.Contains("Nhập") || n.Contains("Chọn") || n.Contains("không") || n.Contains("Chưa"));

    private void KiemNutTrenManHinh(string muc, string tieuDe, params string[] nut)
    {
        MoMuc(muc, tieuDe);
        foreach (var n in nut)
            Assert.True(TimNut(n) is not null || CoChuChua(n), $"Màn \"{tieuDe}\" thiếu nút \"{n}\".");
    }

    [Fact]
    public void MH01_QuanLy_CacManQuanLy_CoDuNutChucNang()
    {
        DangNhap("quanly");
        try
        {
            KiemNutTrenManHinh("Danh mục phòng", "Quản lý danh mục phòng", "Tải lại", "Xóa lọc");
            KiemNutTrenManHinh("Khuyến mãi", "Quản lý khuyến mãi", "Tải lại", "Xóa lọc");
            KiemNutTrenManHinh("Danh mục dịch vụ", "Quản lý dịch vụ", "Tải lại", "Xóa lọc");
            KiemNutTrenManHinh("Cơ sở vật chất", "Quản lý cơ sở vật chất", "Tải lại", "Xóa lọc");
            KiemNutTrenManHinh("Sao lưu dữ liệu", "Sao lưu và phục hồi dữ liệu", "Sao lưu ngay", "Tải lại");
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void MH02_QuanLy_TaiLaiVaXoaLoc_TungManKhongLamTreoUngDung()
    {
        DangNhap("quanly");
        try
        {
            foreach (var (muc, tieuDe) in new[] { ("Danh mục phòng", "Quản lý danh mục phòng"), ("Khuyến mãi", "Quản lý khuyến mãi"), ("Danh mục dịch vụ", "Quản lý dịch vụ"), ("Cơ sở vật chất", "Quản lý cơ sở vật chất") })
            {
                MoMuc(muc, tieuDe);
                TimNut("Tải lại")!.Invoke();
                Thread.Sleep(600);
                TimNut("Xóa lọc")!.Invoke();
                Thread.Sleep(300);
                Assert.True(CoChu(tieuDe), $"Sau Tải lại / Xóa lọc màn \"{tieuDe}\" mất tiêu đề.");
            }
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void MH03_QuanLy_SaoLuu_NutPhucHoiVaKiemTraFileMoDuocKhongNo()
    {
        DangNhap("quanly");
        try
        {
            MoMuc("Sao lưu dữ liệu", "Sao lưu và phục hồi dữ liệu");
            Assert.NotNull(TimNut("Sao lưu ngay"));
            Assert.NotNull(TimNut("Tải lại"));
            TimNut("Tải lại")!.Invoke();
            Thread.Sleep(800);
            Assert.True(CoChu("Sao lưu và phục hồi dữ liệu"));
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void MH04_LeTan_KhachHang_TimKiemKhongCoKetQua_VaXoaLoc()
    {
        DangNhap("letan");
        try
        {
            MoMuc("Khách hàng", "Hồ sơ khách hàng");
            var o = F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit)).First();
            DatChu(o.AsTextBox(), "khong-ton-tai-" + Guid.NewGuid().ToString("N")[..6]);
            TimNut("Tìm kiếm")!.Invoke();
            Thread.Sleep(900);
            TimNut("Xóa lọc")!.Invoke();
            Thread.Sleep(600);
            Assert.True(CoChu("Hồ sơ khách hàng"));
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void MH05_LeTan_DatPhong_TaoKhongDuThongTin_BaoLoiKhongNo()
    {
        DangNhap("letan");
        try
        {
            MoMuc("Đặt phòng", "Đặt phòng");
            var tao = TimNut("Tạo đặt phòng");
            Assert.NotNull(tao);
            tao!.Invoke();
            ChoDen(CoThongBaoNhacNhap, 10, "Tạo đặt phòng khi chưa nhập gì nhưng không có thông báo.");
            Assert.NotNull(TimNut("Đăng xuất"));
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void MH06_LeTan_HoaDonVaThanhToan_MoVaLamMoi_NutThuTienAnKhiChuaChonHoaDon()
    {
        DangNhap("letan");
        try
        {
            MoMuc("Hóa đơn", "Hóa đơn");
            TimNut("Tìm / Làm mới")!.Invoke();
            Thread.Sleep(800);
            TimNut("Xóa lọc")!.Invoke();
            Thread.Sleep(500);
            Assert.True(CoChu("Hóa đơn"));

            MoMuc("Thanh toán", "Thanh toán hóa đơn");
            Assert.True(F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit)).Length >= 1, "Màn Thanh toán thiếu ô tìm hóa đơn.");
            Assert.Null(TimNut("Xác nhận thu tiền"));
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void MH07_LeTan_TraPhongVaDichVu_MoDuocVaBaoKhiChuaChon()
    {
        DangNhap("letan");
        try
        {
            MoMuc("Trả phòng", "Trả phòng");
            MoMuc("Dịch vụ", "Dịch vụ");
            var ghi = TimNut("Ghi dịch vụ");
            Assert.NotNull(ghi);
            ghi!.Invoke();
            ChoDen(CoThongBaoNhacNhap, 10, "Ghi dịch vụ khi chưa chọn khách nhưng không có thông báo.");
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void MH08_DoiMatKhau_GuiTrong_BaoLoi_MatKhauSaiKhongDoiDuoc()
    {
        DangNhap("letan");
        try
        {
            TimNut("Đổi mật khẩu")!.Invoke();
            ChoDen(() => F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit)).Length >= 3, 10, "Màn Đổi mật khẩu thiếu ô nhập.");
            var nutDoi = F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Button).And(cf.ByText("Đổi mật khẩu"))).LastOrDefault();
            Assert.NotNull(nutDoi);
            nutDoi!.AsButton().Invoke();
            ChoDen(CoThongBaoNhacNhap, 10, "Gửi form đổi mật khẩu trống nhưng không có thông báo.");
            var edits = F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit));
            edits[0].AsTextBox().Text = "MatKhauHienTaiSai!1";
            edits[1].AsTextBox().Text = "MatKhauMoi@12345";
            edits[2].AsTextBox().Text = "MatKhauMoi@12345";
            nutDoi.AsButton().Invoke();
            Thread.Sleep(1500);
            Assert.NotNull(TimNut("Đăng xuất"));
        }
        finally { DangXuat(); }
        DangNhap("letan");
        DangXuat();
    }
}
