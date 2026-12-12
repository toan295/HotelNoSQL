using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;

namespace HotelNoSQL.Desktop.UITests;

[Collection(DesktopUiCollection.Name)]
public class ReceptionistUiDeepTests : UiTestBase
{
    public ReceptionistUiDeepTests(DesktopUiFixture fixture) : base(fixture) { }

    private static readonly (string Muc, string TieuDe)[] CacManHinh =
    {
        ("Sơ đồ phòng", "Sơ đồ trạng thái phòng"),
        ("Đặt phòng", "Đặt phòng"),
        ("Nhận phòng", "Nhận phòng"),
        ("Đổi phòng", "Đổi phòng"),
        ("Dịch vụ", "Dịch vụ"),
        ("Trả phòng", "Trả phòng"),
        ("Thanh toán", "Thanh toán hóa đơn"),
        ("Hóa đơn", "Hóa đơn"),
        ("Khách hàng", "Hồ sơ khách hàng"),
    };

    [Fact]
    public void LT01_ThanhBen_DungPhamViLeTan_KhongCoMucQuanLy()
    {
        DangNhap("letan");
        try
        {
            foreach (var (muc, _) in CacManHinh)
                Assert.True(TimNut(muc) is not null, $"Lễ tân thiếu mục \"{muc}\".");
            Assert.NotNull(TimNut("Phiếu đặt phòng"));
            foreach (var cam in new[] { "Danh mục phòng", "Khuyến mãi", "Danh mục dịch vụ", "Cơ sở vật chất", "Báo cáo", "Phân quyền", "Sao lưu dữ liệu", "Nhật ký hệ thống" })
                Assert.True(TimNut(cam) is null, $"Lễ tân không được thấy mục \"{cam}\".");
            Assert.True(CoChuChua("Lễ tân"));
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void LT02_MoLanLuotMoiManHinh_HaiVong_KhongLoi()
    {
        DangNhap("letan");
        try
        {
            for (var vong = 1; vong <= 2; vong++)
                foreach (var (muc, tieuDe) in CacManHinh)
                    MoMuc(muc, tieuDe);
            Assert.NotNull(TimNut("Đăng xuất"));
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void LT03_SoDoPhong_ChiSoKhongCongSuat_CoKhungDoiTrangThai()
    {
        DangNhap("letan");
        try
        {
            ChoDen(() => CoChuChua("TRỐNG, SẠCH") && CoChuChua("CẦN XỬ LÝ"), 20, "Sơ đồ phòng chưa hiện chỉ số.");
            Assert.False(CoChuChua("CÔNG SUẤT"));
            Assert.False(CoChuChua("đã kiểm tra"));
            Assert.True(CoChu("Đổi trạng thái"), "Lễ tân phải thấy khung Đổi trạng thái.");
            var tinhTrang = DocMoiOChon().SingleOrDefault(l => l.Contains("Tất cả phòng"));
            Assert.NotNull(tinhTrang);
            Assert.DoesNotContain(tinhTrang!, x => x.Contains("(V") || x.Contains("(O"));
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void LT04_DoiPhong_CoDuPhan_VaKhongCoDongRongHayChuaDaKiemTra()
    {
        DangNhap("letan");
        try
        {
            MoMuc("Đổi phòng", "Đổi phòng");
            ChoDen(() => CoChu("Gia hạn lưu trú"), 15, "Màn Đổi phòng thiếu phần Gia hạn lưu trú.");
            Assert.False(CoChuChua("đã dọn/kiểm tra"), "Nhãn phòng bán được không được nhắc 'kiểm tra'.");
            Assert.False(CoChuChua("(, "), "Không được có dòng so sánh thiếu tên loại phòng.");
            Assert.NotNull(TimNut("Gia hạn"));
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void LT05_NhanPhong_HaiCheDo_VaNhanKhongChuaDaKiemTra()
    {
        DangNhap("letan");
        try
        {
            MoMuc("Nhận phòng", "Nhận phòng");
            Assert.NotNull(TimNut("2. Khách vãng lai (không đặt trước)"));
            TimNut("2. Khách vãng lai (không đặt trước)")!.Invoke();
            ChoDen(() => CoChuChua("Số đêm ở (bắt buộc"), 10, "Chế độ vãng lai không hiện ô số đêm.");
            Assert.False(CoChuChua("đã dọn/kiểm tra"));
            var batDau = TimNut("1. Khách có phiếu đặt trước") ?? F.MainWindow.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByName("1.", PropertyConditionFlags.MatchSubstring)))?.AsButton();
            Assert.NotNull(batDau);
            batDau!.Invoke();
            ChoDen(() => !CoChuChua("Số đêm ở (bắt buộc"), 10, "Quay về chế độ có phiếu nhưng vẫn hiện ô số đêm vãng lai.");
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void LT06_PhieuDatPhong_CoBoLocVaChiTiet_KhongConKhoiAiTaoAiSua()
    {
        DangNhap("letan");
        try
        {
            var nut = TimNut("Phiếu đặt phòng");
            Assert.NotNull(nut);
            nut!.Invoke();
            ChoDen(() => CoChu("Chi tiết phiếu"), 15, "Không mở được màn Phiếu đặt phòng.");
            Assert.False(CoChuChua("Ai tạo / ai sửa"));
            Assert.True(F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit)).Length >= 1, "Thiếu ô tìm kiếm phiếu.");
        }
        finally { DangXuat(); }
    }

    [Fact]
    public void LT07_DoiVaiTroLienTiep_QuanLyRoiLeTanRoiQuanLy_ThanhBenDoiTheo()
    {
        DangNhap("quanly");
        Assert.NotNull(TimNut("Nhật ký hệ thống"));
        Assert.Null(TimNut("Đổi phòng"));
        DangNhap("letan");
        Assert.Null(TimNut("Nhật ký hệ thống"));
        Assert.NotNull(TimNut("Đổi phòng"));
        DangNhap("quanly");
        Assert.NotNull(TimNut("Nhật ký hệ thống"));
        DangXuat();
    }

    [Fact]
    public void LT08_DangNhapSai_BaoLoiVaKhongVaoHeThong()
    {
        var dangXuat = TimNut("Đăng xuất");
        if (dangXuat is not null) { dangXuat.Invoke(); ChoDen(() => TimNut("Đăng nhập") is not null, 10, "Không về màn đăng nhập."); }
        var edits = F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit));
        DatChu(edits[0].AsTextBox(), "letan");
        edits[1].AsTextBox().Text = "SaiMatKhau!1";
        TimNut("Đăng nhập")!.Invoke();
        ChoDen(() => CoChuChua("Sai") || CoChuChua("không đúng") || CoChuChua("không hợp lệ"), 15, "Đăng nhập sai nhưng không có thông báo lỗi.");
        Assert.Null(TimNut("Đăng xuất"));
        Assert.False(CoChu("Sơ đồ trạng thái phòng"));
    }

    [Fact]
    public void LT09_SoDoPhong_ChonPhongSach_DoiSangChuaDonCanLyDo_RoiTraLai()
    {
        DangNhap("letan");
        try
        {
            ChoDen(() => CoChuChua("TRỐNG, SẠCH"), 20, "Sơ đồ chưa tải.");
            var chu = F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).FirstOrDefault(x => x.Name == "Bán được");
            Assert.NotNull(chu);
            AutomationElement? o = chu;
            while (o is not null && o.ControlType != ControlType.Button) o = o.Parent;
            Assert.NotNull(o);
            var tenPhong = chu!.Parent!.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Select(x => x.Name).First(n => n.Length is > 0 and < 8 && n != "Bán được");
            o.AsButton().Invoke();
            ChoDen(() => CoChu("Tình trạng hiện tại") && CoChuChua("Phòng " + tenPhong), 10, "Chọn ô phòng nhưng không hiện chi tiết.");
            Assert.True(CoChu("Trống, đã dọn") || CoChuChua("Trống, đã dọn"));
            Assert.False(CoChuChua("đã kiểm tra"));

            ChoDen(() => TimNut("Cập nhật") is not null, 10, "Không có nút Cập nhật.");
            TimNut("Cập nhật")!.Invoke();
            ChoDen(() => CoChuChua("lý do"), 10, "Đổi phòng sạch sang bẩn mà không có lý do nhưng không bị nhắc.");
        }
        finally { DangXuat(); }
    }
}
