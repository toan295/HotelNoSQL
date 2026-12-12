using System.Windows.Controls;
using System.Threading.Tasks;
using HotelNoSQL.Desktop.ViewModels;

namespace HotelNoSQL.Desktop.Views;

public partial class D8ThanhToanView : UserControl
{
    public D8ThanhToanView()
    {
        InitializeComponent();
        Unloaded += (_, _) => (DataContext as ThanhToanViewModel)?.DungTheoDoi();
    }

    private async void DanhSach_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count == 0 || !IsLoaded) return;
        await Task.Delay(450);
        if (CuonTrang.Content is not System.Windows.Media.Visual noiDung) return;
        var y = BuocThuTien.TransformToAncestor(noiDung).Transform(new System.Windows.Point(0, 0)).Y;
        CuonTrang.ScrollToVerticalOffset(Math.Max(0, y - 8));
    }
}
