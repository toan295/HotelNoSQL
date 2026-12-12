using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HotelNoSQL.Desktop.Services;

namespace HotelNoSQL.Desktop.ViewModels;

public sealed record ViecKhach(string MoTa, string Nhan, YeuCauMoManHinh YeuCau);

public partial class QuanLyKhachHangViewModel : ObservableObject, IDisposable
{
    public event Action<YeuCauMoManHinh>? MoXuLy;
    public ObservableCollection<ViecKhach> ViecNgay { get; } = [];
    [ObservableProperty] private string tinhTrangHienTai = string.Empty;
    public bool CoViecNgay => !DangThemMoi && KhachHangDaChon is not null && (ViecNgay.Count > 0 || !string.IsNullOrEmpty(TinhTrangHienTai));
    private readonly bool _coQuyenLeTan = AppSession.Current.CoQuyen(QuyenHeThong.ThaoTacLeTan);

    private static readonly Regex SoDTPattern = new(@"^[0-9]{9,15}$", RegexOptions.Compiled);
    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
    private static readonly Regex CccdPattern = new(@"^[A-Za-z0-9]{6,20}$", RegexOptions.Compiled);

    private readonly ApiClient _api;
    private int _lanTai;
    private bool _dangHoanTacChon;
    private (string HoTen, string SoDT, string Cccd, string Email, string DiaChi) _goc = ("", "", "", "", "");

    public ObservableCollection<KhachHangDto> DanhSachKhachHang { get; } = [];
    public ObservableCollection<LichSuLuuTruDto> LichSuLuuTru { get; } = [];
    public ObservableCollection<KhachNghiTrungDto> NghiTrung { get; } = [];
    public ObservableCollection<LichSuHoSoKhachDto> LichSuHoSo { get; } = [];

    [ObservableProperty] private string tuKhoa = string.Empty;
    [ObservableProperty] private string loc = string.Empty;
    [ObservableProperty] private string sapXep = string.Empty;
    [ObservableProperty] private string thongBao = string.Empty;
    [ObservableProperty] private bool thongBaoLaLoi = true;
    [ObservableProperty] private bool dangTai;
    [ObservableProperty] private string tieuDeDanhSach = string.Empty;

    // Tìm bằng Elasticsearch / SQL + gợi ý khi gõ
    [ObservableProperty] private string engineNhan = string.Empty;
    [ObservableProperty] private bool moGoiY;
    [ObservableProperty] private int chiSoGoiY = -1;
    public ObservableCollection<string> GoiY { get; } = [];
    private CancellationTokenSource? _huyGoiY;
    private bool _boQuaGoiY;

    [ObservableProperty] private KhachHangDto? khachHangDaChon;
    [ObservableProperty] private bool dangThemMoi;
    [ObservableProperty] private string trangThaiEmail = string.Empty;
    [ObservableProperty] private string tomTatKhach = string.Empty;
    [ObservableProperty] private string loaiKhachHienThi = string.Empty;

    [ObservableProperty] private string maKhach = string.Empty;
    [ObservableProperty] private string hoTen = string.Empty;
    [ObservableProperty] private string soDT = string.Empty;
    [ObservableProperty] private string cccd = string.Empty;
    [ObservableProperty] private string email = string.Empty;
    [ObservableProperty] private string diaChi = string.Empty;

    [ObservableProperty] private string loiHoTen = string.Empty;
    [ObservableProperty] private string loiSoDT = string.Empty;
    [ObservableProperty] private string loiCccd = string.Empty;
    [ObservableProperty] private string loiEmail = string.Empty;

    public bool CoTheTao { get; } = AppSession.Current.CoQuyen(QuyenHeThong.ThaoTacLeTan) || AppSession.Current.CoQuyen(QuyenHeThong.DuyetNghiepVu);
    public bool CoTheSua { get; } = AppSession.Current.CoQuyen(QuyenHeThong.XemKhachHang);

    public bool CoForm => DangThemMoi || KhachHangDaChon is not null;
    public bool KhongCoForm => !CoForm;
    public bool KhongThemMoi => !DangThemMoi;
    public bool CoThayDoi => CoForm && (HoTen, SoDT, Cccd, Email, DiaChi) != _goc;
    public bool CoNghiTrung => NghiTrung.Count > 0;
    public bool CoLichSuHoSo => LichSuHoSo.Count > 0;
    public bool TrongDanhSach => !DangTai && DanhSachKhachHang.Count == 0;
    public bool KhongSua => !DangThemMoi && KhachHangDaChon is not null && !CoTheSua;
    public string TieuDeForm => DangThemMoi ? "Thêm khách mới" : KhachHangDaChon is null ? "Hồ sơ khách hàng" : $"Hồ sơ khách {MaKhach}";

    public QuanLyKhachHangViewModel(ApiClient api)
    {
        _api = api;
        _ = TimKiemAsync();
    }

    partial void OnHoTenChanged(string value) { LoiHoTen = ""; OnPropertyChanged(nameof(CoThayDoi)); }
    partial void OnSoDTChanged(string value) { LoiSoDT = ""; OnPropertyChanged(nameof(CoThayDoi)); }
    partial void OnCccdChanged(string value) { LoiCccd = ""; OnPropertyChanged(nameof(CoThayDoi)); }
    partial void OnEmailChanged(string value) { LoiEmail = ""; OnPropertyChanged(nameof(CoThayDoi)); }
    partial void OnDiaChiChanged(string value) => OnPropertyChanged(nameof(CoThayDoi));
    partial void OnTuKhoaChanged(string value) => _ = CapNhatGoiYAsync(value);
    partial void OnLocChanged(string value) => _ = TimKiemAsync();
    partial void OnSapXepChanged(string value) => _ = TimKiemAsync();
    partial void OnDangThemMoiChanged(bool value)
    {
        OnPropertyChanged(nameof(CoForm));
        OnPropertyChanged(nameof(KhongCoForm));
        OnPropertyChanged(nameof(TieuDeForm));
        OnPropertyChanged(nameof(KhongSua));
        OnPropertyChanged(nameof(KhongThemMoi));
    }

    partial void OnKhachHangDaChonChanged(KhachHangDto? oldValue, KhachHangDto? newValue)
    {
        OnPropertyChanged(nameof(CoForm));
        OnPropertyChanged(nameof(KhongCoForm));
        OnPropertyChanged(nameof(TieuDeForm));
        OnPropertyChanged(nameof(KhongSua));
        if (_dangHoanTacChon) return;

        if (CoThayDoi && oldValue is not null && !HopThoai.XacNhan("Thay đổi chưa lưu", "Hồ sơ đang sửa chưa được lưu. Chuyển sang khách khác và bỏ các thay đổi này?"))
        {
            _dangHoanTacChon = true;
            KhachHangDaChon = oldValue;
            _dangHoanTacChon = false;
            return;
        }

        DangThemMoi = false;
        if (newValue is null)
        {
            XoaForm();
            return;
        }
        _ = TaiChiTietAsync(newValue.MaKhach);
    }

    private void DatGoc()
    {
        _goc = (HoTen, SoDT, Cccd, Email, DiaChi);
        OnPropertyChanged(nameof(CoThayDoi));
    }

    private void XoaForm()
    {
        MaKhach = HoTen = SoDT = Cccd = Email = DiaChi = TrangThaiEmail = TomTatKhach = LoaiKhachHienThi = TinhTrangHienTai = string.Empty;
        ViecNgay.Clear();
        OnPropertyChanged(nameof(CoViecNgay));
        LoiHoTen = LoiSoDT = LoiCccd = LoiEmail = string.Empty;
        LichSuLuuTru.Clear();
        NghiTrung.Clear();
        LichSuHoSo.Clear();
        OnPropertyChanged(nameof(CoNghiTrung));
        OnPropertyChanged(nameof(CoLichSuHoSo));
        DatGoc();
    }

    private void DatThongBao(string noiDung, bool laLoi)
    {
        ThongBao = noiDung;
        ThongBaoLaLoi = laLoi;
    }

    [RelayCommand]
    private async Task TimKiemAsync()
    {
        var lan = ++_lanTai;
        DangTai = true;
        try
        {
            DongGoiY();
            var ds = await LayDanhSachAsync();
            if (lan != _lanTai) return;
            var dangChon = KhachHangDaChon?.MaKhach;
            DanhSachKhachHang.Clear();
            foreach (var khachHang in ds) DanhSachKhachHang.Add(khachHang);
            TieuDeDanhSach = ds.Count == 0 ? "Không tìm thấy khách nào" : ds.Count >= 100 ? "100+ khách (chỉ hiện 100 đầu - nhập thêm từ khóa để thu hẹp)" : $"{ds.Count} khách";
            if (dangChon is not null)
            {
                _dangHoanTacChon = true;
                KhachHangDaChon = DanhSachKhachHang.FirstOrDefault(x => x.MaKhach == dangChon) ?? KhachHangDaChon;
                _dangHoanTacChon = false;
            }
        }
        catch (LoiYeuCauApi exception)
        {
            if (lan == _lanTai) DatThongBao(exception.Message, true);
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

    // Từ khóa + KHÔNG chọn bộ lọc nâng cao (nhóm khách / sắp xếp mặc định) → tìm văn bản bằng Elasticsearch (API tự fallback SQL).
    // Có bộ lọc nâng cao hoặc không có từ khóa → đường SQL cũ giữ nguyên. Lỗi ở đường mới → rơi về đường cũ.
    private async Task<List<KhachHangDto>> LayDanhSachAsync()
    {
        var tuKhoa = TuKhoa.Trim();
        if (tuKhoa.Length > 0 && string.IsNullOrEmpty(Loc) && string.IsNullOrEmpty(SapXep))
        {
            try
            {
                var kq = await _api.TimKhachElasticAsync(tuKhoa.Length > 100 ? tuKhoa[..100] : tuKhoa, 1, 100);
                EngineNhan = kq.Engine == "elasticsearch" ? "Tìm bằng: Elasticsearch" : "Tìm bằng: SQL (dự phòng)";
                return kq.Items.Select(h => new KhachHangDto
                {
                    MaKhach = h.MaKhach, HoTen = h.HoTen, SoDT = h.SoDT ?? "", Email = h.Email, CCCD = h.Cccd, TuTimKiemVanBan = true
                }).ToList();
            }
            catch (LoiYeuCauApi) { }
            catch (System.Net.Http.HttpRequestException) { }
            var cu = await _api.TimKiemKhachHangAsync(tuKhoa, Loc, SapXep);
            EngineNhan = "Tìm bằng: SQL (dự phòng)";
            return cu;
        }
        EngineNhan = "Tìm bằng: SQL";
        return await _api.TimKiemKhachHangAsync(tuKhoa, Loc, SapXep);
    }

    // ----- Gợi ý khi gõ: debounce 250ms, hủy request cũ, lỗi/ES tắt → im lặng -----
    private async Task CapNhatGoiYAsync(string q)
    {
        _huyGoiY?.Cancel();
        _huyGoiY?.Dispose();
        _huyGoiY = null;
        if (_boQuaGoiY) return;
        q = (q ?? "").Trim();
        if (q.Length < 2) { DongGoiY(); return; }
        var cts = new CancellationTokenSource();
        _huyGoiY = cts;
        try
        {
            await Task.Delay(250, cts.Token);
            var kq = await _api.GoiYKhachAsync(q.Length > 50 ? q[..50] : q, 8, cts.Token);
            if (cts.IsCancellationRequested) return;
            GoiY.Clear();
            foreach (var x in kq.Items.Select(i => i.Label).Where(l => !string.IsNullOrWhiteSpace(l)).Distinct().Take(8)) GoiY.Add(x);
            ChiSoGoiY = -1;
            MoGoiY = GoiY.Count > 0;
        }
        catch (OperationCanceledException) { }
        catch (LoiYeuCauApi) { DongGoiY(); }
        catch (System.Net.Http.HttpRequestException) { DongGoiY(); }
    }

    public void DongGoiY()
    {
        MoGoiY = false;
        ChiSoGoiY = -1;
        GoiY.Clear();
    }

    public void DiChuyenGoiY(int buoc)
    {
        if (!MoGoiY || GoiY.Count == 0) return;
        ChiSoGoiY = ((ChiSoGoiY + buoc) % GoiY.Count + GoiY.Count) % GoiY.Count;
    }

    /// <summary>Chọn gợi ý: điền ô tìm kiếm rồi chạy tìm. Trả false nếu không có gợi ý nào đang chọn.</summary>
    public bool ChonGoiY(string? nhan = null)
    {
        nhan ??= ChiSoGoiY >= 0 && ChiSoGoiY < GoiY.Count ? GoiY[ChiSoGoiY] : null;
        if (nhan is null) return false;
        _huyGoiY?.Cancel();
        _boQuaGoiY = true;
        TuKhoa = nhan;
        _boQuaGoiY = false;
        DongGoiY();
        _ = TimKiemAsync();
        return true;
    }

    public void Dispose()
    {
        _huyGoiY?.Cancel();
        _huyGoiY?.Dispose();
        _huyGoiY = null;
    }

    [RelayCommand]
    private void MoViec(ViecKhach? viec)
    {
        if (viec is null) return;
        if (CoThayDoi && !HopThoai.XacNhan("Thay đổi chưa lưu", "Hồ sơ đang sửa chưa được lưu. Rời màn hình này và bỏ các thay đổi?")) return;
        MoXuLy?.Invoke(viec.YeuCau);
    }

    private const int SoViecToiDaMoiNhom = 3;

    private async Task DungViecNgayAsync(string maKhach, IReadOnlyList<LichSuLuuTruDto> lichSu)
    {
        ViecNgay.Clear();
        var dangO = lichSu.Where(x => x.TrangThai is "DANG_O" or "DA_NHAN_PHONG").ToList();
        var sapToi = lichSu.Where(x => x.TrangThai is "CHO_XAC_NHAN" or "DA_XAC_NHAN").OrderBy(x => x.NgayDonDuKien).ToList();
        var no = lichSu.Where(x => x.MaHoaDon is not null && x.ConNo > 0).OrderByDescending(x => x.ConNo).ToList();
        var choCoc = sapToi.Where(x => x.TrangThai == "CHO_XAC_NHAN").ToList();
        var daCoc = sapToi.Where(x => x.TrangThai == "DA_XAC_NHAN").ToList();
        var tuKhoaKhach = SoDT?.Trim();

        var dong = new List<string>();
        List<LuotLuuTruDto> luot = [];
        if (dangO.Count > 0)
        {
            var taiDuoc = true;
            try { luot = (await _api.GetLuotDangOAsync()).Where(l => dangO.Any(d => d.MaPhieuNhan == l.MaPhieuNhan)).ToList(); } catch (LoiYeuCauApi) { taiDuoc = false; }
            dong.Add(taiDuoc && luot.Count > 0 ? $"Đang ở: {luot.Count} phòng ({string.Join(", ", luot.Take(5).Select(l => l.MaPhong))}{(luot.Count > 5 ? "..." : "")})" : "Đang ở: có lượt lưu trú chưa kết thúc (chưa tải được phòng cụ thể - thử lại)");
        }
        if (sapToi.Count > 0)
            dong.Add($"Booking sắp tới: {sapToi.Count}" + (choCoc.Count > 0 && daCoc.Count > 0 ? $" ({choCoc.Count} chờ thu cọc, {daCoc.Count} đã cọc)" : choCoc.Count > 0 ? $" (chờ thu cọc)" : " (đã cọc)"));
        if (no.Count > 0)
            dong.Add($"Công nợ: {no.Count} hóa đơn, còn {no.Sum(x => x.ConNo):N0}đ");
        TinhTrangHienTai = dong.Count == 0 ? "Hiện không ở khách sạn, không có booking sắp tới và không còn nợ." : string.Join("\n", dong);

        foreach (var l in luot.Take(SoViecToiDaMoiNhom))
        {
            if (!_coQuyenLeTan) break;
            ViecNgay.Add(new ViecKhach($"Phòng {l.MaPhong}: ghi dịch vụ khách dùng", "Dịch vụ", new YeuCauMoManHinh("DICH_VU", MaPhieuNhan: l.MaPhieuNhan, MaPhong: l.MaPhong)));
            ViecNgay.Add(new ViecKhach($"Phòng {l.MaPhong}: đổi phòng / gia hạn", "Đổi phòng", new YeuCauMoManHinh("DOI_PHONG", MaPhieuNhan: l.MaPhieuNhan, MaPhong: l.MaPhong)));
            ViecNgay.Add(new ViecKhach($"Phòng {l.MaPhong}: khách trả phòng (xem folio, lập hóa đơn)", "Trả phòng", new YeuCauMoManHinh("TRA_PHONG", MaPhieuNhan: l.MaPhieuNhan, MaPhong: l.MaPhong)));
        }

        foreach (var p in choCoc.Take(SoViecToiDaMoiNhom))
            ViecNgay.Add(new ViecKhach($"Booking {p.MaPhieuDat}: chờ thu cọc", "Mở booking · thu cọc", new YeuCauMoManHinh("DAT_PHONG", MaPhieuDat: p.MaPhieuDat)));
        if (choCoc.Count > SoViecToiDaMoiNhom)
            ViecNgay.Add(new ViecKhach($"Còn {choCoc.Count - SoViecToiDaMoiNhom} booking chờ thu cọc khác", "Xem tất cả", new YeuCauMoManHinh("DAT_PHONG", TuKhoa: tuKhoaKhach)));
        if (_coQuyenLeTan)
        {
            foreach (var p in daCoc.Take(SoViecToiDaMoiNhom))
                ViecNgay.Add(new ViecKhach($"Booking {p.MaPhieuDat}: đã cọc, làm thủ tục nhận phòng", "Nhận phòng", new YeuCauMoManHinh("NHAN_PHONG", MaPhieuDat: p.MaPhieuDat)));
            if (daCoc.Count > SoViecToiDaMoiNhom)
                ViecNgay.Add(new ViecKhach($"Còn {daCoc.Count - SoViecToiDaMoiNhom} booking đã cọc khác", "Xem tất cả", new YeuCauMoManHinh("DAT_PHONG", TuKhoa: tuKhoaKhach)));
        }

        foreach (var h in no.Take(SoViecToiDaMoiNhom))
            ViecNgay.Add(new ViecKhach($"Hóa đơn {h.MaHoaDon}: còn nợ {h.ConNo:N0}đ", "Thu tiền", new YeuCauMoManHinh("THANH_TOAN", MaHoaDon: h.MaHoaDon)));
        if (no.Count > SoViecToiDaMoiNhom)
            ViecNgay.Add(new ViecKhach($"Còn {no.Count - SoViecToiDaMoiNhom} hóa đơn nợ khác (tổng {no.Skip(SoViecToiDaMoiNhom).Sum(x => x.ConNo):N0}đ)", "Xem tất cả", new YeuCauMoManHinh("HOA_DON", TuKhoa: tuKhoaKhach)));

        if (_coQuyenLeTan)
            ViecNgay.Add(new ViecKhach("Khách muốn đặt phòng mới", "Đặt phòng mới", new YeuCauMoManHinh("DAT_PHONG_MOI", MaKhach: maKhach)));
        OnPropertyChanged(nameof(CoViecNgay));
    }

    [RelayCommand]
    private void XoaBoLoc()
    {
        TuKhoa = string.Empty;
        Loc = string.Empty;
        SapXep = string.Empty;
        _ = TimKiemAsync();
    }

    [RelayCommand]
    private async Task LamMoiAsync()
    {
        if (CoThayDoi && !HopThoai.XacNhan("Thay đổi chưa lưu", "Làm mới sẽ bỏ các thay đổi chưa lưu của hồ sơ đang sửa. Tiếp tục?")) return;
        _dangHoanTacChon = true;
        KhachHangDaChon = null;
        DangThemMoi = false;
        _dangHoanTacChon = false;
        XoaForm();
        TuKhoa = string.Empty;
        Loc = string.Empty;
        SapXep = string.Empty;
        ThongBao = string.Empty;
        await TimKiemAsync();
    }

    [RelayCommand]
    private void ThemMoi()
    {
        if (!CoTheTao) { DatThongBao("Tài khoản của bạn không có quyền tạo hồ sơ khách hàng.", true); return; }
        if (CoThayDoi && !HopThoai.XacNhan("Thay đổi chưa lưu", "Hồ sơ đang sửa chưa được lưu. Bỏ các thay đổi và tạo khách mới?")) return;
        _dangHoanTacChon = true;
        KhachHangDaChon = null;
        _dangHoanTacChon = false;
        XoaForm();
        DangThemMoi = true;
        ThongBao = string.Empty;
    }

    [RelayCommand]
    private void HuyThayDoi()
    {
        if (DangThemMoi) { DangThemMoi = false; XoaForm(); return; }
        (HoTen, SoDT, Cccd, Email, DiaChi) = _goc;
        LoiHoTen = LoiSoDT = LoiCccd = LoiEmail = string.Empty;
        ThongBao = string.Empty;
    }

    private bool HopLe()
    {
        LoiHoTen = string.IsNullOrWhiteSpace(HoTen) ? "Họ tên là bắt buộc." : HoTen.Trim().Length > 100 ? "Họ tên tối đa 100 ký tự." : "";
        LoiSoDT = string.IsNullOrWhiteSpace(SoDT) ? "Số điện thoại là bắt buộc." : !SoDTPattern.IsMatch(SoDT.Trim()) ? "Số điện thoại chỉ gồm 9-15 chữ số." : "";
        LoiCccd = string.IsNullOrWhiteSpace(Cccd) ? "" : Cccd.Contains('*') ? "Đây là số đã che - nhập số đầy đủ hoặc để nguyên hồ sơ." : !CccdPattern.IsMatch(Cccd.Trim()) ? "CCCD/giấy tờ chỉ gồm chữ và số (6-20 ký tự)." : "";
        LoiEmail = string.IsNullOrWhiteSpace(Email) ? "" : !EmailPattern.IsMatch(Email.Trim()) ? "Email không hợp lệ." : "";
        return LoiHoTen == "" && LoiSoDT == "" && LoiCccd == "" && LoiEmail == "";
    }

    [RelayCommand]
    private async Task LuuAsync()
    {
        if (!DangThemMoi && KhachHangDaChon is null) { DatThongBao("Chọn một khách hàng để cập nhật, hoặc bấm \"Thêm khách mới\".", true); return; }
        if (!DangThemMoi && !CoTheSua) { DatThongBao("Tài khoản của bạn chỉ được xem hồ sơ khách hàng.", true); return; }
        if (!CoThayDoi) { DatThongBao("Hồ sơ chưa có thay đổi nào để lưu.", false); return; }
        if (!HopLe()) { DatThongBao("Vui lòng sửa các ô báo lỗi màu đỏ rồi lưu lại.", true); return; }

        var request = new YeuCauKhachHang(HoTen.Trim(), SoDT.Trim(), string.IsNullOrWhiteSpace(Cccd) ? null : Cccd.Trim(),
            string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(), string.IsNullOrWhiteSpace(DiaChi) ? null : DiaChi.Trim());
        try
        {
            ThongBao = string.Empty;
            var trung = await _api.KiemTraKhachTrungAsync(request, DangThemMoi ? null : KhachHangDaChon!.MaKhach);
            var chacChan = trung.Where(x => x.Muc == "CHAC_CHAN").ToList();
            if (chacChan.Count > 0)
            {
                DatThongBao("Không lưu được - trùng với khách đã có: " + string.Join(" | ", chacChan.Select(x => x.HienThi)), true);
                return;
            }
            var nghiNgo = trung.Where(x => x.Muc == "NGHI_NGO").ToList();
            if (nghiNgo.Count > 0 && !HopThoai.XacNhan("Có thể trùng khách",
                    "Hệ thống thấy khách có thể đã tồn tại:\n\n" + string.Join("\n", nghiNgo.Select(x => "• " + x.HienThi)) + "\n\nVẫn lưu hồ sơ này?"))
                return;

            string ma;
            if (DangThemMoi)
            {
                var moi = await _api.TaoKhachHangAsync(request);
                ma = moi.MaKhach;
                DatThongBao($"Đã tạo khách {moi.HoTen} (mã {ma}).", false);
            }
            else
            {
                ma = KhachHangDaChon!.MaKhach;
                await _api.CapNhatKhachHangAsync(ma, request);
                DatThongBao("Đã lưu thông tin khách hàng.", false);
            }

            DangThemMoi = false;
            _dangHoanTacChon = true;
            KhachHangDaChon = null;
            _dangHoanTacChon = false;
            await TimKiemAsync();
            var chon = DanhSachKhachHang.FirstOrDefault(x => x.MaKhach == ma);
            if (chon is null)
            {
                TuKhoa = ma; Loc = ""; await TimKiemAsync();
                chon = DanhSachKhachHang.FirstOrDefault(x => x.MaKhach == ma);
            }
            _dangHoanTacChon = true;
            KhachHangDaChon = chon;
            _dangHoanTacChon = false;
            await TaiChiTietAsync(ma);
        }
        catch (LoiYeuCauApi exception)
        {
            switch (exception.MaLoi)
            {
                case "SDT_DA_TON_TAI": case "SO_DIEN_THOAI_KHONG_HOP_LE": LoiSoDT = exception.Message; break;
                case "CCCD_DA_TON_TAI": case "CCCD_KHONG_HOP_LE": LoiCccd = exception.Message; break;
                case "EMAIL_DA_TON_TAI": case "EMAIL_KHONG_HOP_LE": LoiEmail = exception.Message; break;
                case "THIEU_HO_TEN": LoiHoTen = exception.Message; break;
            }
            DatThongBao("Chưa lưu được: " + exception.Message, true);
        }
    }

    private async Task TaiChiTietAsync(string ma)
    {
        try
        {
            var chiTiet = await _api.GetChiTietKhachHangAsync(ma);
            if (KhachHangDaChon?.MaKhach != ma) return;

            MaKhach = chiTiet.MaKhach;
            HoTen = chiTiet.HoTen;
            SoDT = chiTiet.SoDT;
            Cccd = chiTiet.CCCD ?? string.Empty;
            Email = chiTiet.Email ?? string.Empty;
            DiaChi = chiTiet.DiaChi ?? string.Empty;
            TrangThaiEmail = string.IsNullOrWhiteSpace(chiTiet.Email) ? "Chưa có email" : "";
            LoaiKhachHienThi = chiTiet.LoaiKhachHienThi;
            TomTatKhach = $"{chiTiet.SoLuotO} lượt lưu trú" + (chiTiet.LanOCuoi is { } d ? $" (mới nhất {d:dd/MM/yyyy})" : "")
                + $" · tổng chi tiêu {chiTiet.TongChiTieu:N0}đ · còn nợ {chiTiet.ConNo:N0}đ"
                + (chiTiet.SoLuotHuy > 0 ? $" · hủy {chiTiet.SoLuotHuy}" : "") + (chiTiet.SoLuotKhongDen > 0 ? $" · không đến {chiTiet.SoLuotKhongDen}" : "")
                + (chiTiet.DangO ? " · ĐANG Ở" : "");

            LichSuLuuTru.Clear();
            foreach (var luot in chiTiet.LichSuLuuTru) LichSuLuuTru.Add(luot);
            NghiTrung.Clear();
            foreach (var t in chiTiet.NghiTrung) NghiTrung.Add(t);
            LichSuHoSo.Clear();
            foreach (var l in chiTiet.LichSuHoSo) LichSuHoSo.Add(l);
            OnPropertyChanged(nameof(CoNghiTrung));
            OnPropertyChanged(nameof(CoLichSuHoSo));
            LoiHoTen = LoiSoDT = LoiCccd = LoiEmail = string.Empty;
            DatGoc();
            await DungViecNgayAsync(ma, chiTiet.LichSuLuuTru);
            if (KhachHangDaChon?.MaKhach != ma) return;
        }
        catch (LoiYeuCauApi exception)
        {
            DatThongBao($"Không tải được hồ sơ khách {ma}: {exception.Message}", true);
        }
    }
}
