using System.Windows;
using System.Windows.Controls;
using HotelNoSQL.Desktop.ViewModels;

namespace HotelNoSQL.Desktop.Views;

public partial class D21DoiMatKhauView : UserControl
{
    public D21DoiMatKhauView()
    {
        InitializeComponent();
    }

    private async void DoiButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DoiMatKhauViewModel viewModel)
            return;

        var thanhCong = await viewModel.DoiAsync(MatKhauCu.Password, MatKhauMoi.Password, NhapLai.Password);
        if (!thanhCong)
        {
            MatKhauMoi.Clear();
            NhapLai.Clear();
        }
    }
}
