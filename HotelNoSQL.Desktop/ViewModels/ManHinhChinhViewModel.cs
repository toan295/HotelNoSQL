using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HotelNoSQL.Desktop.Services;

namespace HotelNoSQL.Desktop.ViewModels;

public sealed record YeuCauMoManHinh(string ManHinh, string? MaPhieuDat = null, string? MaPhieuNhan = null, string? MaPhong = null, string? MaHoaDon = null, string? MaKhach = null, string? TuKhoa = null);

public partial class ManHinhChinhViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private readonly AppSession _session;
    [ObservableProperty] private object currentViewModel;
    [ObservableProperty] private string manHinhDangChon = "";

    public ManHinhChinhViewModel(ApiClient api, AppSession session)
    {
        _api = api;
        _session = session;
        _api.SessionExpired += TrenPhienHetHan;
        _api.BiTuChoiQuyen += TrenBiTuChoiQuyen;
        currentViewModel = TaoManHinhDangNhap();
    }

    private static void ChayTrenUi(Action hanhDong)
    {
        if (Application.Current?.Dispatcher.CheckAccess() == false)
            Application.Current.Dispatcher.Invoke(hanhDong);
        else
            hanhDong();
    }

    private void TrenPhienHetHan() => ChayTrenUi(() =>
    {
        if (!DaDangNhap) return;
        _session.Clear();
        _api.ClearAccessToken();
        CurrentViewModel = TaoManHinhDangNhap();
    });

    private bool _dangLamMoiQuyen;

    private void TrenBiTuChoiQuyen() => ChayTrenUi(() => _ = LamMoiQuyenAsync());

    private async Task LamMoiQuyenAsync()
    {
        if (_dangLamMoiQuyen || !DaDangNhap) return;
        _dangLamMoiQuyen = true;
        try
        {
            var quyen = await _api.GetQuyenCuaToiAsync();
            _session.DatQuyen(quyen.Quyen);
            CapNhatQuyenHienThi();
            (CurrentViewModel as DashboardViewModel)?.LamMoiQuyen();
        }
        catch (LoiYeuCauApi) {  }
        catch (System.Net.Http.HttpRequestException) { }
        finally { _dangLamMoiQuyen = false; }
    }

    public bool DaDangNhap => CurrentViewModel is not DangNhapViewModel;

    public bool CoQuyenXemPhong => _session.CoQuyen(QuyenHeThong.XemPhong);
    public bool CoQuyenLeTan => _session.CoQuyen(QuyenHeThong.ThaoTacLeTan);
    public bool CoQuyenKhachHang => _session.CoQuyen(QuyenHeThong.XemKhachHang);
    public bool CoQuyenDatPhong => _session.CoQuyen(QuyenHeThong.XemDatPhong);
    public bool CoQuyenThanhToan => _session.CoQuyen(QuyenHeThong.ThanhToan);
    public bool CoQuyenBaoCao => _session.CoQuyen(QuyenHeThong.XemBaoCao);
    public bool CoQuyenPhong => _session.CoQuyen(QuyenHeThong.QuanLyPhong);
    public bool CoQuyenKhuyenMai => _session.CoQuyen(QuyenHeThong.QuanLyKhuyenMai);
    public bool CoQuyenDichVu => _session.CoQuyen(QuyenHeThong.QuanLyDichVu);
    public bool CoQuyenQuanTri => _session.CoQuyen(QuyenHeThong.QuanTriHeThong);
    public bool CoQuyenDuyet => _session.CoQuyen(QuyenHeThong.DuyetNghiepVu);
    public bool CoQuyenNhatKy => _session.CoQuyen(QuyenHeThong.XemNhatKy);
    public bool CoQuyenHoaDon => CoQuyenThanhToan || CoQuyenBaoCao;
    public bool CoQuyenGiamSat => CoQuyenBaoCao || CoQuyenQuanTri;
    public bool CoQuyenNoiDung => NoiDungMongoViewModel.CoQuyenMoManHinh(_session);

    public bool CoNhomVanHanh => CoQuyenXemPhong || CoQuyenLeTan || CoQuyenKhachHang || CoQuyenDatPhong || CoQuyenHoaDon;
    public bool CoNhomDanhMuc => CoQuyenPhong || CoQuyenKhuyenMai || CoQuyenDichVu;
    public bool CoNhomHeThong => CoQuyenBaoCao || CoQuyenQuanTri || CoQuyenNhatKy || CoQuyenNoiDung;

    public string VaiTroHienThi => (string.IsNullOrWhiteSpace(_session.HoTen) ? "" : _session.HoTen + " · ") + _session.VaiTro switch
    {
        "QUAN_LY" => "Quản lý",
        "LE_TAN" => "Lễ tân",
        _ => _session.VaiTro ?? ""
    };

    private void CapNhatQuyenHienThi()
    {
        OnPropertyChanged(nameof(VaiTroHienThi));
        OnPropertyChanged(nameof(CoQuyenXemPhong));
        OnPropertyChanged(nameof(CoQuyenLeTan));
        OnPropertyChanged(nameof(CoQuyenKhachHang));
        OnPropertyChanged(nameof(CoQuyenDatPhong));
        OnPropertyChanged(nameof(CoQuyenThanhToan));
        OnPropertyChanged(nameof(CoQuyenBaoCao));
        OnPropertyChanged(nameof(CoQuyenPhong));
        OnPropertyChanged(nameof(CoQuyenKhuyenMai));
        OnPropertyChanged(nameof(CoQuyenDichVu));
        OnPropertyChanged(nameof(CoQuyenQuanTri));
        OnPropertyChanged(nameof(CoQuyenNhatKy));
        OnPropertyChanged(nameof(CoQuyenDuyet));
        OnPropertyChanged(nameof(CoQuyenHoaDon));
        OnPropertyChanged(nameof(CoQuyenGiamSat));
        OnPropertyChanged(nameof(CoQuyenNoiDung));
        OnPropertyChanged(nameof(CoNhomVanHanh));
        OnPropertyChanged(nameof(CoNhomDanhMuc));
        OnPropertyChanged(nameof(CoNhomHeThong));
    }

    partial void OnCurrentViewModelChanging(object value) => (CurrentViewModel as IDisposable)?.Dispose();

    partial void OnCurrentViewModelChanged(object value)
    {
        OnPropertyChanged(nameof(DaDangNhap));
        CapNhatQuyenHienThi();
        ManHinhDangChon = value switch
        {
            QuanLyKhachHangViewModel => "d9",
            DashboardViewModel => "d2",
            DatPhongViewModel => "d3",
            NhanPhongViewModel => "d4",
            DoiPhongViewModel => "d5",
            DichVuSuDungViewModel => "d6",
            TraPhongViewModel => "d7",
            ThanhToanViewModel => "d8",
            PhanQuyenViewModel => "d15",
            SaoLuuViewModel => "d16",
            NhatKyViewModel => "d24",
            GiamSatNoSqlViewModel => "d25",
            NoiDungMongoViewModel => "d26",
            BaoCaoViewModel => "d17",
            QuanLyDatPhongViewModel => "d19",
            HoaDonViewModel => "d20",
            DoiMatKhauViewModel => "d21",
            QuanLyDanhMucPhongViewModel => "d11",
            QuanLyKhuyenMaiViewModel => "d12",
            QuanLyDichVuViewModel => "d13",
            QuanLyCoSoVatChatViewModel => "d14",
            _ => ""
        };
    }

    private DangNhapViewModel TaoManHinhDangNhap()
    {
        var login = new DangNhapViewModel(_api, _session);
        login.LoginSucceeded += DieuHuongSauDangNhap;
        return login;
    }

    private void DieuHuongSauDangNhap()
    {
        if (CoQuyenXemPhong) HienThiDashboard();
        else if (CoQuyenThanhToan) HienThiHoaDon();
        else if (CoQuyenBaoCao) HienThiBaoCao();
        else if (CoQuyenPhong) HienThiPhong();
        else if (CoQuyenQuanTri) HienThiPhanQuyen();
        else if (CoQuyenKhachHang) HienThiKhachHang();
        else if (CoQuyenDatPhong) HienThiQuanLyDatPhong();
        else HienThiDoiMatKhau();
    }

    private void MoTheoTen(string manHinh)
    {
        switch (manHinh)
        {
            case "PHONG": if (CoQuyenPhong) HienThiPhong(); else HienThiDashboard(); break;
            case "LUU_TRU": HienThiDashboard(); break;
            case "DAT_PHONG": HienThiQuanLyDatPhong(); break;
            case "HOA_DON": if (CoQuyenHoaDon) HienThiHoaDon(); else HienThiBaoCao(); break;
            case "SAO_LUU": HienThiSaoLuu(); break;
            case "NHAT_KY": HienThiNhatKy(); break;
            case "NHAN_VIEN": HienThiPhanQuyen(); break;
        }
    }

    [RelayCommand]
    private void HienThiKhachHang()
    {
        if (!CoQuyenKhachHang) return;
        var khach = new QuanLyKhachHangViewModel(_api);
        khach.MoXuLy += MoXuLyTuManHinh;
        CurrentViewModel = khach;
    }

    private void MoXuLyTuManHinh(YeuCauMoManHinh y)
    {
        switch (y.ManHinh)
        {
            case "DAT_PHONG":
                if (!CoQuyenDatPhong) return;
                var datPhong = new QuanLyDatPhongViewModel(_api, CoQuyenLeTan, CoQuyenDuyet);
                datPhong.MoXuLy += MoXuLyTuManHinh;
                CurrentViewModel = datPhong;
                if (y.MaPhieuDat is not null) _ = datPhong.MoPhieuAsync(y.MaPhieuDat);
                else if (!string.IsNullOrWhiteSpace(y.TuKhoa)) _ = datPhong.LocTheoTuKhoaAsync(y.TuKhoa);
                break;
            case "DAT_PHONG_MOI":
                if (!CoQuyenLeTan) return;
                var datMoi = new DatPhongViewModel(_api);
                CurrentViewModel = datMoi;
                if (y.MaKhach is not null) _ = datMoi.ChonKhachAsync(y.MaKhach);
                break;
            case "NHAN_PHONG":
                if (!CoQuyenLeTan) return;
                var nhan = new NhanPhongViewModel(_api);
                CurrentViewModel = nhan;
                if (y.MaPhieuDat is not null) _ = nhan.MoPhieuAsync(y.MaPhieuDat);
                else if (y.MaPhong is not null) _ = nhan.MoVangLaiAsync(y.MaPhong);
                break;
            case "TRA_PHONG":
                if (!CoQuyenLeTan) return;
                CurrentViewModel = TaoTraPhong(y.MaPhieuNhan, y.MaPhong);
                break;
            case "DOI_PHONG":
                if (CoQuyenLeTan) CurrentViewModel = new DoiPhongViewModel(_api, y.MaPhieuNhan, y.MaPhong);
                break;
            case "DICH_VU":
                if (CoQuyenLeTan) CurrentViewModel = new DichVuSuDungViewModel(_api, y.MaPhieuNhan, y.MaPhong);
                break;
            case "THANH_TOAN":
                if (CoQuyenThanhToan) CurrentViewModel = new ThanhToanViewModel(_api, y.MaHoaDon);
                break;
            case "SO_DO_PHONG":
                if (CoQuyenXemPhong) HienThiDashboard();
                break;
            case "HOA_DON":
                if (!CoQuyenHoaDon) return;
                var dsHoaDon = new HoaDonViewModel(_api, y.TuKhoa);
                dsHoaDon.MoThanhToan += maHoaDon => CurrentViewModel = new ThanhToanViewModel(_api, maHoaDon);
                CurrentViewModel = dsHoaDon;
                break;
            case "PHONG" or "SAO_LUU":
                MoTheoTen(y.ManHinh);
                break;
        }
    }

    [RelayCommand]
    private void HienThiDashboard()
    {
        if (!CoQuyenXemPhong) return;
        var soDo = new DashboardViewModel(_api);
        soDo.MoManHinh += MoTheoTen;
        soDo.MoXuLy += MoXuLyTuManHinh;
        CurrentViewModel = soDo;
    }
    [RelayCommand] private void HienThiDatPhong() { if (CoQuyenLeTan) CurrentViewModel = new DatPhongViewModel(_api); }
    [RelayCommand] private void HienThiNhanPhong() { if (CoQuyenLeTan) CurrentViewModel = new NhanPhongViewModel(_api); }
    [RelayCommand] private void HienThiDoiPhong() { if (CoQuyenLeTan) CurrentViewModel = new DoiPhongViewModel(_api); }
    [RelayCommand] private void HienThiDichVuSuDung() { if (CoQuyenLeTan) CurrentViewModel = new DichVuSuDungViewModel(_api); }
    [RelayCommand]
    private void HienThiTraPhong()
    {
        if (!CoQuyenLeTan)
            return;

        CurrentViewModel = TaoTraPhong(null, null);
    }

    private TraPhongViewModel TaoTraPhong(string? maPhieuNhan, string? maPhong)
    {
        var manHinhTraPhong = new TraPhongViewModel(_api, maPhieuNhan, maPhong);
        manHinhTraPhong.HoaDonDaTao += maHoaDon =>
            CurrentViewModel = new ThanhToanViewModel(_api, maHoaDon);
        return manHinhTraPhong;
    }
    [RelayCommand] private void HienThiThanhToan() { if (CoQuyenThanhToan) CurrentViewModel = new ThanhToanViewModel(_api); }

    [RelayCommand] private void HienThiPhong() { if (CoQuyenPhong) CurrentViewModel = new QuanLyDanhMucPhongViewModel(_api); }
    [RelayCommand] private void HienThiKhuyenMai() { if (CoQuyenKhuyenMai) CurrentViewModel = new QuanLyKhuyenMaiViewModel(_api); }
    [RelayCommand] private void HienThiDichVu() { if (CoQuyenDichVu) CurrentViewModel = new QuanLyDichVuViewModel(_api); }
    [RelayCommand] private void HienThiCoSoVatChat() { if (CoQuyenPhong) CurrentViewModel = new QuanLyCoSoVatChatViewModel(_api); }
    [RelayCommand]
    private void HienThiQuanLyDatPhong()
    {
        if (!CoQuyenDatPhong) return;
        var datPhong = new QuanLyDatPhongViewModel(_api, CoQuyenLeTan, CoQuyenDuyet);
        datPhong.MoXuLy += MoXuLyTuManHinh;
        CurrentViewModel = datPhong;
    }
    [RelayCommand]
    private void HienThiHoaDon()
    {
        if (!CoQuyenHoaDon)
            return;

        var danhSach = new HoaDonViewModel(_api);
        danhSach.MoThanhToan += maHoaDon => CurrentViewModel = new ThanhToanViewModel(_api, maHoaDon);
        CurrentViewModel = danhSach;
    }

    [RelayCommand]
    private void HienThiDoiMatKhau()
    {
        var manHinh = new DoiMatKhauViewModel(_api);
        manHinh.DaDoiMatKhau += () =>
        {
            _session.Clear();
            _api.ClearAccessToken();
            CurrentViewModel = TaoManHinhDangNhap();
        };
        CurrentViewModel = manHinh;
    }
    [RelayCommand] private void HienThiPhanQuyen() { if (CoQuyenQuanTri) CurrentViewModel = new PhanQuyenViewModel(_api); }
    [RelayCommand] private void HienThiNhatKy() { if (CoQuyenNhatKy) CurrentViewModel = new NhatKyViewModel(_api); }
    [RelayCommand] private void HienThiGiamSatNoSql() { if (CoQuyenGiamSat) CurrentViewModel = new GiamSatNoSqlViewModel(_api); }
    [RelayCommand] private void HienThiNoiDungMongo() { if (CoQuyenNoiDung) CurrentViewModel = new NoiDungMongoViewModel(_api); }
    [RelayCommand] private void HienThiSaoLuu() { if (CoQuyenQuanTri) CurrentViewModel = new SaoLuuViewModel(_api); }
    [RelayCommand]
    private void HienThiBaoCao()
    {
        if (!CoQuyenBaoCao) return;
        var baoCao = new BaoCaoViewModel(_api);
        CurrentViewModel = baoCao;
    }

    [RelayCommand]
    private async Task DangXuatAsync()
    {
        try { await _api.LogoutAsync(); }
        catch (LoiYeuCauApi) {  }

        _session.Clear();
        _api.ClearAccessToken();
        CurrentViewModel = TaoManHinhDangNhap();
    }
}
