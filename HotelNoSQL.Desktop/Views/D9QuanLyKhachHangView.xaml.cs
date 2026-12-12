using System.Windows.Controls;
using System.Windows.Input;
using HotelNoSQL.Desktop.ViewModels;

namespace HotelNoSQL.Desktop.Views;

public partial class D9QuanLyKhachHangView : UserControl
{
    public D9QuanLyKhachHangView()
    {
        InitializeComponent();
    }

    // Điều hướng gợi ý bằng bàn phím: ↓/↑ chọn, Enter chọn gợi ý đang sáng (điền ô + tìm), Esc đóng. Enter khi không có gợi ý → nút "Tìm kiếm" (IsDefault) như cũ.
    private void TuKhoaBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not QuanLyKhachHangViewModel vm || !vm.MoGoiY) return;
        switch (e.Key)
        {
            case Key.Down: vm.DiChuyenGoiY(+1); e.Handled = true; break;
            case Key.Up: vm.DiChuyenGoiY(-1); e.Handled = true; break;
            case Key.Escape: vm.DongGoiY(); e.Handled = true; break;
            case Key.Enter:
                if (vm.ChiSoGoiY >= 0 && vm.ChonGoiY()) { e.Handled = true; TuKhoaBox.CaretIndex = TuKhoaBox.Text.Length; }
                else vm.DongGoiY();
                break;
        }
    }

    private void GoiYItem_Click(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is QuanLyKhachHangViewModel vm && sender is ListBoxItem item && item.DataContext is string nhan)
        {
            vm.ChonGoiY(nhan);
            e.Handled = true;
        }
    }
}
