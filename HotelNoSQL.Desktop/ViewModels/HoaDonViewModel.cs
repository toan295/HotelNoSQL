using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HotelNoSQL.Desktop.Services;

namespace HotelNoSQL.Desktop.ViewModels;

public partial class HoaDonViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private int _lanTai;
    private int _lanTaiChiTiet;

    public event Action<string>? MoThanhToan;

    public ObservableCollection<HoaDonTomTatDto> DanhSach { get; } = [];

    [ObservableProperty] private string tuKhoa = "";
    [ObservableProperty] private string locTrangThai = "";
    [ObservableProperty] private string locDacBiet = "";
    [ObservableProperty] private DateTime? tuNgay;
    [ObservableProperty] private DateTime? denNgay;
    [ObservableProperty] private string sapXep = "";
    [ObservableProperty] private HoaDonTomTatDto? hoaDonDaChon;
    [ObservableProperty] private ThongKeHoaDonDto? thongKe;
    [ObservableProperty] private TongQuanHoaDonDto? tongQuan;
    [ObservableProperty] private string capNhatLuc = "";
    [ObservableProperty] private string thongBao = "";
    [ObservableProperty] private bool thongBaoLaLoi = true;
    [ObservableProperty] private bool dangTai;

    public bool CoTheThanhToan { get; } = AppSession.Current.CoQuyen(QuyenHeThong.ThanhToan);
    public bool CheDoChiXem => !CoTheThanhToan;
    public bool LaLeTan { get; } = AppSession.Current.CoQuyen(QuyenHeThong.ThaoTacLeTan) && !AppSession.Current.CoQuyen(QuyenHeThong.DuyetNghiepVu);
    public bool HienDieuChinh => CoTheThanhToan && !LaLeTan;
    public string PhuDe => LaLeTan
        ? "Tra cứu hóa đơn theo khách, phòng, mã; chọn một hóa đơn để xem của ai, booking/phòng nào, cơ cấu tiền, ai thu và còn nợ bao nhiêu, rồi bấm Mở thanh toán để thu tiền."
        : CoTheThanhToan
        ? "Chọn một hóa đơn để thấy của ai, booking/phòng nào, ai thu và lịch sử thao tác. Thẻ thống kê tính trên toàn bộ hóa đơn khớp bộ lọc."
        : "Chọn một hóa đơn để xem của ai, booking/phòng nào, cơ cấu tiền, ai thu và còn nợ bao nhiêu. Thẻ thống kê tính trên toàn bộ hóa đơn khớp bộ lọc.";

    public bool CoThongKe => ThongKe is not null;
    public bool CoTongQuan => TongQuan is not null;
    public bool TrongDanhSach => !DangTai && DanhSach.Count == 0;
    public string TieuDeDanhSach => $"{DanhSach.Count} hóa đơn" + (ThongKe is { } t && t.TongHoaDon > DanhSach.Count ? $" (hiển thị {DanhSach.Count}/{t.TongHoaDon}, thu hẹp bộ lọc để xem phần còn lại)" : "");

    public HoaDonViewModel(ApiClient api, string? tuKhoaBanDau = null)
    {
        _api = api;
        if (!string.IsNullOrWhiteSpace(tuKhoaBanDau)) TuKhoa = tuKhoaBanDau.Trim();
        _ = TaiAsync();
    }

    private BoLocHoaDon BoLoc() => new()
    {
        TuKhoa = TuKhoa, TrangThai = LocTrangThai, DacBiet = LocDacBiet, TuNgay = TuNgay, DenNgay = DenNgay, SapXep = SapXep
    };

    partial void OnHoaDonDaChonChanged(HoaDonTomTatDto? value)
    {
        TongQuan = null;
        if (value is not null) _ = TaiChiTietAsync(value.MaHD);
    }

    partial void OnTongQuanChanged(TongQuanHoaDonDto? value)
    {
        OnPropertyChanged(nameof(CoTongQuan));
    }

    partial void OnThongKeChanged(ThongKeHoaDonDto? value)
    {
        OnPropertyChanged(nameof(CoThongKe));
        OnPropertyChanged(nameof(TieuDeDanhSach));
    }

    private async Task TaiChiTietAsync(string maHD)
    {
        var lan = ++_lanTaiChiTiet;
        try
        {
            var tongQuan = await _api.GetTongQuanHoaDonAsync(maHD);
            if (HoaDonDaChon?.MaHD != maHD || lan != _lanTaiChiTiet) return;
            TongQuan = tongQuan;
        }
        catch (LoiYeuCauApi loi)
        {
            if (HoaDonDaChon?.MaHD == maHD) DatThongBao($"Không tải được chi tiết hóa đơn {maHD}: {loi.Message}", true);
        }
    }

    private void DatThongBao(string noiDung, bool laLoi)
    {
        ThongBao = noiDung;
        ThongBaoLaLoi = laLoi;
    }

    partial void OnLocTrangThaiChanged(string value) => _ = TaiAsync();
    partial void OnLocDacBietChanged(string value) => _ = TaiAsync();
    partial void OnSapXepChanged(string value) => _ = TaiAsync();
    partial void OnTuNgayChanged(DateTime? value) => _ = TaiAsync();
    partial void OnDenNgayChanged(DateTime? value) => _ = TaiAsync();

    [RelayCommand]
    private void XoaBoLoc()
    {
        TuKhoa = "";
        LocTrangThai = "";
        LocDacBiet = "";
        SapXep = "";
        TuNgay = null;
        DenNgay = null;
        _ = TaiAsync();
    }

    [RelayCommand]
    private void LocNhanh(string kieu)
    {
        switch (kieu)
        {
            case "NO": LocTrangThai = ""; LocDacBiet = ""; SapXep = "con_no"; break;
            case "QUA_HAN": LocTrangThai = ""; LocDacBiet = "QUA_HAN"; SapXep = "qua_han"; break;
            default: LocTrangThai = ""; LocDacBiet = ""; SapXep = ""; break;
        }
    }

    [RelayCommand]
    private async Task TaiAsync()
    {
        var lan = ++_lanTai;
        DangTai = true;
        try
        {
            var loc = BoLoc();
            var danhSachTask = _api.GetDanhSachHoaDonAsync(loc);
            var thongKeTask = _api.GetThongKeHoaDonAsync(loc);
            var danhSach = await danhSachTask;
            var thongKe = await thongKeTask;
            if (lan != _lanTai) return;

            var dangChon = HoaDonDaChon?.MaHD;
            DanhSach.Clear();
            foreach (var hoaDon in danhSach) DanhSach.Add(hoaDon);
            ThongKe = thongKe;
            CapNhatLuc = $"Cập nhật {thongKe.CapNhatLuc:HH:mm:ss}";
            if (dangChon is not null) HoaDonDaChon = DanhSach.FirstOrDefault(x => x.MaHD == dangChon);
            OnPropertyChanged(nameof(TieuDeDanhSach));
            ThongBao = "";
        }
        catch (LoiYeuCauApi loi)
        {
            if (lan == _lanTai) DatThongBao(loi.Message, true);
        }
        finally
        {
            if (lan == _lanTai)
            {
                DangTai = false;
                OnPropertyChanged(nameof(TrongDanhSach));
            }
        }
    }

    [RelayCommand]
    private void MoThanhToanHoaDon()
    {
        if (!CoTheThanhToan) return;
        if (HoaDonDaChon is null)
        {
            ThongBao = "Vui lòng chọn một hóa đơn trong bảng.";
            return;
        }

        MoThanhToan?.Invoke(HoaDonDaChon.MaHD);
    }
}
