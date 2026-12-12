using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;

namespace HotelNoSQL.Desktop.UITests;

[Collection(DesktopUiCollection.Name)]
public class ManagerUiTests
{
    private readonly DesktopUiFixture _f;

    public ManagerUiTests(DesktopUiFixture fixture) => _f = fixture;

    private static void ChoDen(Func<bool> dieuKien, int giay, string thongDiepThatBai)
    {
        var hetHan = DateTime.UtcNow.AddSeconds(giay);
        while (DateTime.UtcNow < hetHan)
        {
            if (dieuKien()) return;
            Thread.Sleep(200);
        }
        Assert.True(dieuKien(), thongDiepThatBai);
    }

    private AutomationElement? TimChu(string noiDung) => _f.MainWindow.FindFirstDescendant(cf => cf.ByText(noiDung));

    private AutomationElement? TimTheoId(string id) => _f.MainWindow.FindFirstDescendant(cf => cf.ByAutomationId(id));

    private Button? TimNut(string ten) => _f.MainWindow.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByText(ten)))?.AsButton();

    private bool CoChuBatDau(string tienTo) => _f.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Any(t => t.Name.StartsWith(tienTo));

    private void MoMucThanhBen(string ten, Func<bool> daMo, string thongDiepThatBai)
    {
        var nut = TimNut(ten);
        Assert.True(nut is not null, $"Không thấy mục \"{ten}\" trên thanh bên.");
        nut!.Invoke();
        ChoDen(daMo, 15, thongDiepThatBai);
    }

    private void DangNhapQuanLy()
    {
        var dangXuat = TimNut("Đăng xuất");
        if (dangXuat is not null)
        {
            dangXuat.Invoke();
            ChoDen(() => TimNut("Đăng nhập") is not null, 10, "Đăng xuất không quay về màn hình đăng nhập.");
        }

        var edits = _f.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit));
        Assert.True(edits.Length >= 2);
        edits[0].AsTextBox().Text = "quanly";
        edits[1].AsTextBox().Text = "Demo@123";
        TimNut("Đăng nhập")!.Invoke();

        ChoDen(() => TimChu("Sơ đồ trạng thái phòng") is not null, 20, "Quản lý đăng nhập xong nhưng không vào sơ đồ phòng (D2).");
        Assert.NotNull(TimChu("Nguyễn Văn Quản · Quản lý"));
    }

    private void DangXuat()
    {
        TimNut("Đăng xuất")?.Invoke();
        ChoDen(() => TimNut("Đăng nhập") is not null, 10, "Đăng xuất không quay về màn hình đăng nhập.");
    }

    [Fact]
    public void Quanly_ThanhBenDungPhamViDeCuong_CoNhatKyHeThong()
    {
        DangNhapQuanLy();
        try
        {
            foreach (var daBo in new[] { "Bảng điều hành", "Bảng giá", "Phê duyệt", "Gói dịch vụ", "Nhật ký hoạt động", "Chi phí", "Buồng phòng" })
                Assert.Null(TimNut(daBo));

            foreach (var co in new[] { "Sơ đồ phòng", "Danh mục phòng", "Khuyến mãi", "Danh mục dịch vụ", "Báo cáo", "Phân quyền", "Sao lưu dữ liệu", "Nhật ký hệ thống" })
                Assert.True(TimNut(co) is not null, $"Thiếu mục \"{co}\" trên thanh bên Quản lý.");
        }
        finally
        {
            DangXuat();
        }
    }

    [Fact]
    public void Quanly_GiamSatNoSql_MoDuoc_CoBonTheTrangThai_VaNutLamMoi()
    {
        DangNhapQuanLy();
        try
        {
            MoMucThanhBen("Giám sát NoSQL", () => TimTheoId("GiamSatCacThe") is not null && TimChu("Giám sát NoSQL") is not null,
                "Bấm \"Giám sát NoSQL\" nhưng không mở được màn hình (D25).");

            // Bốn thẻ luôn hiển thị (kể cả khi Docker tắt: chữ "Ngừng"/"Chưa rõ" thay vì để trắng màn hình).
            foreach (var ten in new[] { "MongoDB", "Redis", "Cassandra", "Elasticsearch" })
                ChoDen(() => TimChu(ten) is not null, 15, $"Thiếu thẻ trạng thái {ten}.");
            ChoDen(() => _f.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Any(t => t.Name is "Hoạt động" or "Ngừng" or "Tắt cấu hình" or "Chưa rõ"),
                15, "Thẻ trạng thái không có chữ mô tả (không chỉ dựa vào màu).");
            Assert.NotNull(TimTheoId("GiamSatLamMoi"));
            Assert.NotNull(TimTheoId("GiamSatGiuPhong"));
            Assert.NotNull(TimTheoId("GiamSatKhoaDangNhap"));
        }
        finally
        {
            DangXuat();
        }
    }

    [Fact]
    public void Quanly_NoiDungMongo_MoDuoc_ThayBonTab_VaNhanMongo()
    {
        DangNhapQuanLy();
        try
        {
            MoMucThanhBen("Nội dung & đánh giá", () => TimTheoId("NoiDungTabs") is not null && TimTheoId("NoiDungNhanMongo") is not null,
                "Bấm \"Nội dung & đánh giá\" nhưng không mở được màn hình (D26).");
            Assert.True(CoChuBatDau("Dữ liệu lưu trong MongoDB"), "Thiếu nhãn \"Dữ liệu lưu trong MongoDB\".");

            // Quản lý có đủ quyền cho cả bốn tab.
            foreach (var id in new[] { "TabDuyetDanhGia", "TabFaq", "TabHoSo", "TabNhatKyCa" })
                ChoDen(() => TimTheoId(id) is not null, 10, $"Quản lý không thấy tab {id}.");

            // Tab đầu (Duyệt đánh giá) có bộ lọc + lưới; Mongo tắt thì hiện NoticeBar chứ không văng lỗi.
            ChoDen(() => TimTheoId("DanhGiaBang") is not null && TimTheoId("DanhGiaLoc") is not null, 10, "Tab Duyệt đánh giá thiếu lưới/bộ lọc.");
            TimTheoId("TabFaq")!.AsTabItem().Select();
            ChoDen(() => TimTheoId("FaqBang") is not null && TimTheoId("FaqNhapSql") is not null, 10, "Tab FAQ thiếu lưới/nút nhập SQL.");
            TimTheoId("TabHoSo")!.AsTabItem().Select();
            ChoDen(() => TimTheoId("HoSo_Luu") is not null && TimTheoId("HoSo_HoanTac") is not null, 10, "Tab Hồ sơ loại phòng thiếu nút Lưu/Hoàn tác.");
            TimTheoId("TabNhatKyCa")!.AsTabItem().Select();
            ChoDen(() => TimTheoId("NhatKyCaBang") is not null && TimTheoId("NhatKyCaLuu") is not null, 10, "Tab Nhật ký ca thiếu lưới/nút Lưu.");
        }
        finally
        {
            DangXuat();
        }
    }

    [Fact]
    public void Quanly_NhatKy_TabCassandra_MoDuoc_VaTabSqlVanDung()
    {
        DangNhapQuanLy();
        try
        {
            MoMucThanhBen("Nhật ký hệ thống", () => TimTheoId("NhatKyTabCassandra") is not null && TimTheoId("NhatKyBang") is not null,
                "Màn Nhật ký không có đủ hai tab (SQL và Cassandra).");

            TimTheoId("NhatKyTabCassandra")!.AsTabItem().Select();
            ChoDen(() => TimTheoId("CassandraKieu") is not null, 10, "Tab Cassandra không hiện bộ chọn kiểu truy vấn.");
            Assert.True(CoChuBatDau("Dữ liệu từ Cassandra"), "Thiếu ghi chú dữ liệu đồng bộ bất đồng bộ.");
            Assert.NotNull(TimTheoId("CassandraTruyVan"));

            // Cassandra tắt hay chạy thì tab SQL cũ vẫn dùng được.
            TimTheoId("NhatKyTabSql")!.AsTabItem().Select();
            ChoDen(() => _f.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Any(t => t.Name.Contains(" dòng · trang ")),
                15, "Quay lại tab SQL nhưng không thấy dòng tóm tắt nhật ký.");
        }
        finally
        {
            DangXuat();
        }
    }

    [Fact]
    public void Quanly_NhatKyHeThong_MoDuocVaLocDuoc()
    {
        DangNhapQuanLy();
        try
        {
            MoMucThanhBen("Nhật ký hệ thống", () => TimChu("Nhật ký hệ thống") is not null && TimTheoId("NhatKyBang") is not null,
                "Bấm \"Nhật ký hệ thống\" nhưng không mở được màn hình (D24).");
            Assert.True(CoChuBatDau("Ai đã làm gì"), "Thiếu dòng mô tả của màn Nhật ký.");

            ChoDen(() => CoChuBatDau("") && _f.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Any(t => t.Name.Contains(" dòng · trang ")),
                20, "Nhật ký chưa hiện dòng tóm tắt \"n dòng · trang x/y\".");

            var oTaiKhoan = TimTheoId("NhatKyTaiKhoan")!.AsTextBox();
            oTaiKhoan.Text = "khong_co_tai_khoan_nay";
            TimTheoId("NhatKyLoc")!.AsButton().Invoke();
            ChoDen(() => TimChu("Không có dòng nhật ký nào khớp bộ lọc.") is not null, 15, "Lọc tài khoản không tồn tại mà vẫn còn dòng nhật ký.");

            TimTheoId("NhatKyXoaLoc")!.AsButton().Invoke();
            ChoDen(() => _f.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Any(t => t.Name.Contains(" dòng · trang ")),
                15, "Bấm Xóa lọc nhưng nhật ký không hiện lại.");

            foreach (var cam in new[] { "Thêm", "Sửa", "Xóa", "Lưu" })
                Assert.Null(TimNut(cam));
        }
        finally
        {
            DangXuat();
        }
    }

    [Fact]
    public void Quanly_BaoCaoCoBonTab_VaSoDoPhongGomTheoTang()
    {
        DangNhapQuanLy();
        try
        {
            MoMucThanhBen("Báo cáo", () => TimNut("Công nợ") is not null && TimNut("Doanh thu") is not null, "Bấm \"Báo cáo\" nhưng không thấy các tab.");
            foreach (var tab in new[] { "Tổng quan", "Doanh thu", "Đặt phòng", "Công nợ" })
                Assert.NotNull(TimNut(tab));
            foreach (var daBo in new[] { "Vận hành các bộ phận", "Vấn đề", "Truy vết" })
                Assert.Null(TimNut(daBo));

            MoMucThanhBen("Sơ đồ phòng", () => TimChu("Sơ đồ trạng thái phòng") is not null, "Bấm \"Sơ đồ phòng\" nhưng không thấy màn hình.");
            ChoDen(() => _f.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))
                .Any(t => t.Name.StartsWith("Tầng 1") && t.Name.Contains("phòng")), 15, "Sơ đồ phòng chưa gom theo tầng (thiếu tiêu đề \"Tầng 1 · n phòng\").");
        }
        finally
        {
            DangXuat();
        }
    }
}
