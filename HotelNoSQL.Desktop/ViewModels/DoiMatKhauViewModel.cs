using CommunityToolkit.Mvvm.ComponentModel;
using HotelNoSQL.Desktop.Services;

namespace HotelNoSQL.Desktop.ViewModels;

public partial class DoiMatKhauViewModel : ObservableObject
{
    private const int DoDaiToiThieu = 8;

    private readonly ApiClient _api;

    public event Action? DaDoiMatKhau;

    [ObservableProperty] private string thongBao = "";
    [ObservableProperty] private bool thongBaoLaLoi = true;
    [ObservableProperty] private bool dangXuLy;
    [ObservableProperty] private bool daDoiXong;

    public DoiMatKhauViewModel(ApiClient api) => _api = api;

    public async Task<bool> DoiAsync(string matKhauCu, string matKhauMoi, string nhapLai)
    {
        if (DangXuLy || DaDoiXong) return false;

        if (string.IsNullOrEmpty(matKhauCu))
            return Loi("Vui lòng nhập mật khẩu hiện tại.");
        if (matKhauMoi.Length < DoDaiToiThieu)
            return Loi($"Mật khẩu mới phải có ít nhất {DoDaiToiThieu} ký tự.");
        if (matKhauMoi != nhapLai)
            return Loi("Mật khẩu nhập lại không khớp.");
        if (matKhauMoi == matKhauCu)
            return Loi("Mật khẩu mới phải khác mật khẩu hiện tại.");

        DangXuLy = true;
        try
        {
            await _api.DoiMatKhauAsync(matKhauCu, matKhauMoi);
            DaDoiXong = true;
            ThongBaoLaLoi = false;
            ThongBao = "Đã đổi mật khẩu. Vui lòng đăng nhập lại bằng mật khẩu mới...";
            await Task.Delay(1800);
            DaDoiMatKhau?.Invoke();
            return true;
        }
        catch (LoiYeuCauApi loi)
        {
            return Loi(loi.Message);
        }
        finally
        {
            DangXuLy = false;
        }
    }

    private bool Loi(string noiDung)
    {
        ThongBaoLaLoi = true;
        ThongBao = noiDung;
        return false;
    }
}
