using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;

namespace HotelNoSQL.Desktop.UITests;

[Collection(DesktopUiCollection.Name)]
public class ReceptionistUiTests
{
    private readonly DesktopUiFixture _f;

    public ReceptionistUiTests(DesktopUiFixture fixture) => _f = fixture;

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

    private Button? TimNut(string ten) => _f.MainWindow.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByText(ten)))?.AsButton();

    private static void DatChu(TextBox o, string giaTri)
    {
        for (var i = 0; i < 5; i++)
        {
            o.Text = giaTri;
            Thread.Sleep(150);
            if (o.Text == giaTri) return;
        }
        Assert.Equal(giaTri, o.Text);
    }

    private void DangNhap(string tenDangNhap)
    {
        var dangXuat = TimNut("Đăng xuất");
        if (dangXuat is not null)
        {
            dangXuat.Invoke();
            ChoDen(() => TimNut("Đăng nhập") is not null, 10, "Đăng xuất không quay về màn hình đăng nhập.");
        }

        var edits = _f.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit));
        Assert.True(edits.Length >= 2);
        DatChu(edits[0].AsTextBox(), tenDangNhap);
        edits[1].AsTextBox().Text = "Demo@123";
        TimNut("Đăng nhập")!.Invoke();
        ChoDen(() => TimChu("Sơ đồ trạng thái phòng") is not null, 20, "Lễ tân đăng nhập xong nhưng không vào sơ đồ phòng (D2).");
    }

    private void DangXuat()
    {
        TimNut("Đăng xuất")?.Invoke();
        ChoDen(() => TimNut("Đăng nhập") is not null, 10, "Đăng xuất không quay về màn hình đăng nhập.");
    }

    private void MoMucThanhBen(string ten, string tieuDeTrang)
    {
        var nut = TimNut(ten);
        Assert.True(nut is not null, $"Không thấy mục \"{ten}\" trên thanh bên.");
        nut!.Invoke();
        ChoDen(() => TimChu(tieuDeTrang) is not null, 15, $"Bấm \"{ten}\" nhưng không thấy màn hình có tiêu đề \"{tieuDeTrang}\".");
    }

    [Fact]
    public void LeTan_NoiDungMongo_ChiThayTabNhatKyCa()
    {
        DangNhap("letan");
        try
        {
            var nut = TimNut("Nội dung & đánh giá");
            Assert.True(nut is not null, "Lễ tân phải thấy mục \"Nội dung & đánh giá\" (để ghi nhật ký ca).");
            nut!.Invoke();
            ChoDen(() => _f.MainWindow.FindFirstDescendant(cf => cf.ByAutomationId("TabNhatKyCa")) is not null, 15, "Lễ tân không thấy tab Nhật ký ca.");
            foreach (var id in new[] { "TabDuyetDanhGia", "TabFaq", "TabHoSo" })
                Assert.True(_f.MainWindow.FindFirstDescendant(cf => cf.ByAutomationId(id)) is null, $"Lễ tân không được thấy tab {id}.");
            ChoDen(() => _f.MainWindow.FindFirstDescendant(cf => cf.ByAutomationId("NhatKyCaLuu")) is not null, 10, "Tab Nhật ký ca thiếu nút Lưu.");
        }
        finally
        {
            DangXuat();
        }
    }

    [Fact]
    public void LeTan_DoiPhongCoGiaHan_NhanPhongCoNhanSomVaSoDemVangLai()
    {
        DangNhap("letan");
        try
        {
            MoMucThanhBen("Đổi phòng", "Chọn khách đang ở → chọn phòng mới → xem hạng, giá, chênh lệch → ghi lý do → xác nhận. Nâng hạng luôn thu chênh lệch giá.");
            Assert.NotNull(TimChu("Gia hạn lưu trú"));
            Assert.NotNull(TimNut("Gia hạn"));
            Assert.NotNull(TimChu("Trả phòng (dự kiến)"));

            MoMucThanhBen("Nhận phòng", "Chọn cách nhận: khách có phiếu đặt (kiểm tra khách, ngày, cọc, từng phòng rồi xác nhận) hoặc khách vãng lai không đặt trước.");
            TimNut("2. Khách vãng lai (không đặt trước)")!.Invoke();
            ChoDen(() => TimChu("Số đêm ở (bắt buộc, từ 1)") is not null, 10, "Chế độ khách vãng lai không hiện ô số đêm ở.");
            Assert.NotNull(TimChu("Số đêm ở (bắt buộc, từ 1)"));

            MoMucThanhBen("Phiếu đặt phòng", "Theo dõi toàn bộ phiếu đặt phòng theo nguồn, trạng thái, loại (cá nhân/đoàn), hủy và không đến. Lễ tân xác nhận cọc, hủy theo chính sách; ngoại lệ do Quản lý xử lý và có ghi nhật ký.");
            Assert.NotNull(TimChu("Chi tiết phiếu"));
        }
        finally
        {
            DangXuat();
        }
    }
}
