using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;

namespace HotelNoSQL.Desktop.UITests;

public abstract class UiTestBase
{
    protected readonly DesktopUiFixture F;

    protected UiTestBase(DesktopUiFixture fixture) => F = fixture;

    protected static void ChoDen(Func<bool> dieuKien, int giay, string thongDiepThatBai)
    {
        var hetHan = DateTime.UtcNow.AddSeconds(giay);
        while (DateTime.UtcNow < hetHan)
        {
            if (dieuKien()) return;
            Thread.Sleep(200);
        }
        Assert.True(dieuKien(), thongDiepThatBai);
    }

    protected IEnumerable<string> TatCaChu()
        => F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Select(t => t.Name).Where(n => !string.IsNullOrEmpty(n));

    protected bool CoChu(string chinhXac) => TatCaChu().Any(n => n == chinhXac);
    protected bool CoChuChua(string phan) => TatCaChu().Any(n => n.Contains(phan));

    protected Button? TimNut(string ten) => F.MainWindow.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByText(ten)))?.AsButton();

    protected AutomationElement? TimTheoId(string id) => F.MainWindow.FindFirstDescendant(cf => cf.ByAutomationId(id));

    protected static void DatChu(TextBox o, string giaTri)
    {
        for (var i = 0; i < 5; i++)
        {
            o.Text = giaTri;
            Thread.Sleep(150);
            if (o.Text == giaTri) return;
        }
        Assert.Equal(giaTri, o.Text);
    }

    protected void DangNhap(string tenDangNhap, string cho = "Sơ đồ trạng thái phòng")
    {
        var dangXuat = TimNut("Đăng xuất");
        if (dangXuat is not null)
        {
            dangXuat.Invoke();
            ChoDen(() => TimNut("Đăng nhập") is not null, 10, "Đăng xuất không quay về màn hình đăng nhập.");
        }
        var edits = F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit));
        Assert.True(edits.Length >= 2);
        DatChu(edits[0].AsTextBox(), tenDangNhap);
        edits[1].AsTextBox().Text = "Demo@123";
        TimNut("Đăng nhập")!.Invoke();
        ChoDen(() => CoChu(cho), 25, $"{tenDangNhap} đăng nhập xong nhưng không thấy \"{cho}\".");
    }

    protected void DangXuat()
    {
        TimNut("Đăng xuất")?.Invoke();
        ChoDen(() => TimNut("Đăng nhập") is not null, 10, "Đăng xuất không quay về màn hình đăng nhập.");
    }

    protected void MoMuc(string mucThanhBen, string tieuDe)
    {
        var nut = TimNut(mucThanhBen);
        Assert.True(nut is not null, $"Không thấy mục \"{mucThanhBen}\" trên thanh bên.");
        nut!.Invoke();
        ChoDen(() => CoChu(tieuDe), 15, $"Bấm \"{mucThanhBen}\" nhưng không thấy trang có tiêu đề \"{tieuDe}\".");
    }

    protected List<List<string>> DocMoiOChon()
    {
        var kq = new List<List<string>>();
        foreach (var o in F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.ComboBox)))
        {
            var cb = o.AsComboBox();
            try
            {
                cb.Expand();
                Thread.Sleep(250);
                kq.Add(cb.Items.Select(i => TenMuc(i.Name)).ToList());
            }
            finally { try { cb.Collapse(); } catch { } }
        }
        return kq;
    }

    private static string TenMuc(string ten)
    {
        var m = System.Text.RegularExpressions.Regex.Match(ten ?? "", @"Ten = (.*) \}$");
        return m.Success ? m.Groups[1].Value : ten ?? "";
    }

    protected List<string> TieuDeCot()
        => F.MainWindow.FindAllDescendants(cf => cf.ByControlType(ControlType.HeaderItem)).Select(h => h.Name).Where(n => !string.IsNullOrEmpty(n)).ToList();
}
