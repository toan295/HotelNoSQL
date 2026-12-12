using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;

namespace HotelNoSQL.Desktop.UITests;

[Collection(DesktopUiCollection.Name)]
public class LoginUiTests
{
    private readonly DesktopUiFixture _f;

    public LoginUiTests(DesktopUiFixture fixture) => _f = fixture;

    private (TextBox TenDangNhap, TextBox MatKhau, Button DangNhap) LayControlD1()
    {
        var edits = _f.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit));
        Assert.True(edits.Length >= 2, $"Kỳ vọng ≥ 2 ô nhập trên D1, tìm thấy {edits.Length}.");
        var nut = _f.MainWindow.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByText("Đăng nhập")))
            ?? throw new InvalidOperationException("Không tìm thấy nút Đăng nhập trên D1.");
        return (edits[0].AsTextBox(), edits[1].AsTextBox(), nut.AsButton());
    }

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

    [Fact]
    public void DangNhap_SaiRoiDung_HienLoiDung_GiuTenDangNhap_VaoDuocD2()
    {
        var (txtTen, txtMatKhau, btnDangNhap) = LayControlD1();
        DatChu(txtTen, "letan");
        txtMatKhau.Text = "MatKhauSai@123";
        btnDangNhap.Invoke();

        ChoDen(() => _f.MainWindow.FindFirstDescendant(cf => cf.ByText("Sai tài khoản hoặc mật khẩu.")) is not null, 10,
            "Không tìm thấy thông báo 'Sai tài khoản hoặc mật khẩu.' sau khi đăng nhập sai — đây chính là lỗi D-01 nếu tái hiện.");

        var (txtTenSau, txtMatKhau2, btnDangNhap2) = LayControlD1();
        Assert.Equal("letan", txtTenSau.Text);

        txtMatKhau2.Text = "Demo@123";
        btnDangNhap2.Invoke();

        ChoDen(() => _f.MainWindow.FindFirstDescendant(cf => cf.ByText("Sơ đồ trạng thái phòng")) is not null, 10,
            "Đăng nhập với mật khẩu đúng (ngay sau 1 lần sai) không thành công / không vào được sơ đồ phòng (D2).");
        Assert.NotNull(_f.MainWindow.FindFirstDescendant(cf => cf.ByText("Trần Thị Tân · Lễ tân")));
    }
}
