using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HotelNoSQL.Desktop.Services;

namespace HotelNoSQL.Desktop.ViewModels;

public sealed record ChiSoSoDo(string Nhan, string GiaTri, string Phu, string Loc, string MucDo = "");

public partial class DashboardViewModel : ObservableObject, IDisposable
{
    private readonly ApiClient _api;
    private readonly System.Windows.Threading.DispatcherTimer _dongHo;
    private List<PhongDto> _tatCa = [];
    private int _lanTaiChiTiet;

    public ObservableCollection<PhongDto> DanhSachPhong { get; } = [];
    public ObservableCollection<string> TrangThaiDuocPhep { get; } = [];
    public ObservableCollection<ChiSoSoDo> ChiSo { get; } = [];

    public ObservableCollection<TangPhongViewModel> PhongTheoTang { get; } = [];

    public static IReadOnlyList<LuaChon> BoLocTuyChon { get; } =
    [
        new("", "Tất cả phòng"), new("CAN_XU_LY", "Chỉ phòng cần xử lý (có cảnh báo)"), new("VC", "Trống, đã dọn"), new("VD", "Trống, chưa dọn"),
        new("OC", "Đang có khách"), new("OD", "Có khách, cần dọn"), new("OOO", "Ngừng phục vụ / bảo trì")
    ];

    public static IReadOnlyList<LuaChon> LocBanTuyChon { get; } =
    [
        new("", "Mọi khả năng bán"), new("BAN_DUOC", "Bán được ngay"), new("DA_GIU", "Đã giữ cho khách đến"), new("KHONG_BAN", "Không bán được")
    ];
    public static IReadOnlyList<LuaChon> LocKhachTuyChon { get; } =
    [
        new("", "Mọi phòng"), new("DANG_O", "Đang có khách ở"), new("SAP_DEN", "Có khách sắp đến"), new("KHONG_KHACH", "Không có khách")
    ];
    public ObservableCollection<LuaChon> Tangs { get; } = [new("", "Tất cả tầng")];
    public ObservableCollection<LuaChon> LoaiPhongs { get; } = [new("", "Tất cả loại phòng")];
    [ObservableProperty] private string locTang = "";
    [ObservableProperty] private string locLoaiPhong = "";
    [ObservableProperty] private string locBan = "";
    [ObservableProperty] private string locKhach = "";
    [ObservableProperty] private string soHienThi = "";

    [ObservableProperty] private PhongDto? phongDaChon;
    [ObservableProperty] private ChiTietPhongDto? chiTiet;
    [ObservableProperty] private string trangThaiMoi = "";
    [ObservableProperty] private string ghiChu = "";
    [ObservableProperty] private string thongBao = "";
    [ObservableProperty] private bool thongBaoLaLoi = true;
    [ObservableProperty] private string locTinhTrang = "";
    [ObservableProperty] private string tuKhoa = "";
    [ObservableProperty] private string capNhatLuc = "";
    [ObservableProperty] private string tomTatHienThi = "";
    [ObservableProperty] private bool dangLuu;

    [ObservableProperty] private bool duLieuCu;

    public event Action<string>? MoManHinh;

    public event Action<YeuCauMoManHinh>? MoXuLy;

    public bool CoQuyenLeTan { get; } = AppSession.Current.CoQuyen(QuyenHeThong.ThaoTacLeTan);
    public bool CoKhachDangOHienTai => CoQuyenLeTan && ChiTiet?.KhachDangO is not null;
    private DatPhongSapToiDto? DatSapToiNhanDuoc => ChiTiet?.DatPhongSapToi.FirstOrDefault(x => x.NgayDon <= DateOnly.FromDateTime(DateTime.Today));
    public bool CoTheNhanTheoBooking => CoQuyenLeTan && PhongDaChon?.TinhTrang is "VC" && DatSapToiNhanDuoc is { TrangThai: "DA_XAC_NHAN" };
    public bool CoTheNhanVangLai => CoQuyenLeTan && PhongDaChon?.BanDuocNgay == true;
    public bool CoTheMoBooking => CoQuyenMoDatPhong && ChiTiet?.DatPhongSapToi.Count > 0;

    [RelayCommand] private void TraPhongDangO() { if (ChiTiet?.KhachDangO is { } k && PhongDaChon is not null) MoXuLy?.Invoke(new YeuCauMoManHinh("TRA_PHONG", MaPhieuNhan: k.MaPhieuNhan, MaPhong: PhongDaChon.MaPhong)); }
    [RelayCommand] private void GiaHanDoiPhongDangO() { if (ChiTiet?.KhachDangO is { } k && PhongDaChon is not null) MoXuLy?.Invoke(new YeuCauMoManHinh("DOI_PHONG", MaPhieuNhan: k.MaPhieuNhan, MaPhong: PhongDaChon.MaPhong)); }
    [RelayCommand] private void DichVuDangO() { if (ChiTiet?.KhachDangO is { } k && PhongDaChon is not null) MoXuLy?.Invoke(new YeuCauMoManHinh("DICH_VU", MaPhieuNhan: k.MaPhieuNhan, MaPhong: PhongDaChon.MaPhong)); }
    [RelayCommand] private void NhanTheoBooking() { if (DatSapToiNhanDuoc is { } d) MoXuLy?.Invoke(new YeuCauMoManHinh("NHAN_PHONG", MaPhieuDat: d.MaPhieuDat)); }
    [RelayCommand] private void NhanVangLai() { if (PhongDaChon is not null) MoXuLy?.Invoke(new YeuCauMoManHinh("NHAN_PHONG", MaPhong: PhongDaChon.MaPhong)); }
    [RelayCommand] private void MoBookingCuaPhong() { var ma = ChiTiet?.DatPhongSapToi.FirstOrDefault()?.MaPhieuDat ?? ChiTiet?.KhachDangO?.MaPhieuDat; if (ma is not null) MoXuLy?.Invoke(new YeuCauMoManHinh("DAT_PHONG", MaPhieuDat: ma)); }

    public bool CanLyDo => TrangThaiMoi == "OOO" || (TrangThaiMoi == "VD" && PhongDaChon?.TinhTrang is "VC");
    public string NhacLyDo => TrangThaiMoi == "OOO" ? "Bắt buộc nhập lý do khi đưa phòng vào bảo trì / khóa phòng (có ghi nhật ký)."
        : "Bắt buộc nhập lý do khi đưa phòng đã dọn trở lại bẩn - có ghi nhật ký.";
    public bool CoThaoTacDuocPhep => TrangThaiDuocPhep.Count > 0;
    partial void OnTrangThaiMoiChanged(string value) { OnPropertyChanged(nameof(CanLyDo)); OnPropertyChanged(nameof(NhacLyDo)); }

    public bool LaQuanLy => AppSession.Current.CoQuyen(QuyenHeThong.DuyetNghiepVu);

    public string ThongTinTinhTrang => PhongDaChon is null ? "" :
        $"{PhongDaChon.TinhTrangHienThi} {PhongDaChon.TuLucHienThi}" + (string.IsNullOrWhiteSpace(PhongDaChon.LyDoTinhTrang) ? "" : $" - {PhongDaChon.LyDoTinhTrang}");

    private static bool LaKhoaMo(string? cu, string moi) => cu == "OOO" || moi == "OOO";
    public bool CoTheKhoaMo => AppSession.Current.CoQuyen(QuyenHeThong.KhoaMoPhong);
    public bool CoQuyenMoDatPhong => AppSession.Current.CoQuyen(QuyenHeThong.XemDatPhong);
    public bool CoTheDoiTrangThai => AppSession.Current.CoQuyen(QuyenHeThong.DoiTinhTrangPhong);
    public bool CheDoChiXem => !CoTheDoiTrangThai;
    public string MoTaManHinh => CoTheDoiTrangThai
        ? "Tình trạng từng phòng theo tầng - bấm vào một ô phòng để xem lý do tình trạng, khách / đặt phòng liên quan, lịch sử và đổi trạng thái (nếu được phép)."
        : "Chỉ xem: tình trạng từng phòng theo tầng - bấm vào một ô phòng để xem lý do tình trạng, khách / đặt phòng liên quan và lịch sử.";
    public string GhiChuChiXem => "Tài khoản này chỉ được xem tình trạng phòng (đổi tình trạng cần quyền riêng).";

    public string GoiYXacNhanDon =>
        CoTheDoiTrangThai && !CoTheKhoaMo && PhongDaChon?.TinhTrang == "OOO" ? "Phòng đang bảo trì: chỉ Quản lý mở lại phòng."
        : CoTheDoiTrangThai && !CoTheKhoaMo && PhongDaChon is not null ? "Muốn khóa phòng để bảo trì? Báo Quản lý quyết định."
        : "";
    public bool CoGoiYXacNhanDon => !string.IsNullOrEmpty(GoiYXacNhanDon);

    public void LamMoiQuyen()
    {
        OnPropertyChanged(nameof(CoTheDoiTrangThai));
        OnPropertyChanged(nameof(CheDoChiXem));
        OnPropertyChanged(nameof(CoTheKhoaMo));
        OnPropertyChanged(nameof(GoiYXacNhanDon));
        OnPropertyChanged(nameof(CoGoiYXacNhanDon));
    }

    public bool CoChiTiet => ChiTiet is not null;
    public bool CoCanhBaoPhong => !string.IsNullOrEmpty(ChiTiet?.CanhBao);
    public bool CoKhachDangO => ChiTiet?.KhachDangO is not null;
    public bool CoDatPhongSapToi => ChiTiet?.DatPhongSapToi.Count > 0;

    public DashboardViewModel(ApiClient api, string? maPhongMoSan = null)
    {
        _api = api;
        _ = TaiLanDauAsync(maPhongMoSan);
        _dongHo = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _dongHo.Tick += (_, _) => { if (!DangLuu) _ = TaiDuLieuAsync(); };
        _dongHo.Start();
    }

    private async Task TaiLanDauAsync(string? maPhongMoSan)
    {
        await TaiDuLieuAsync();
        if (maPhongMoSan is null) return;
        PhongDaChon = _tatCa.FirstOrDefault(x => x.MaPhong == maPhongMoSan);
        if (PhongDaChon is null) DatThongBao($"Không tìm thấy phòng {maPhongMoSan}.", true);
    }

    public void Dispose() => _dongHo.Stop();

    partial void OnLocTinhTrangChanged(string value) => AplBoLoc();
    partial void OnTuKhoaChanged(string value) => AplBoLoc();
    partial void OnLocTangChanged(string value) => AplBoLoc();
    partial void OnLocLoaiPhongChanged(string value) => AplBoLoc();
    partial void OnLocBanChanged(string value) => AplBoLoc();
    partial void OnLocKhachChanged(string value) => AplBoLoc();

    partial void OnChiTietChanged(ChiTietPhongDto? value)
    {
        OnPropertyChanged(nameof(CoKhachDangOHienTai));
        OnPropertyChanged(nameof(CoTheNhanTheoBooking));
        OnPropertyChanged(nameof(CoTheNhanVangLai));
        OnPropertyChanged(nameof(CoTheMoBooking));
        OnPropertyChanged(nameof(CoChiTiet));
        OnPropertyChanged(nameof(CoCanhBaoPhong));
        OnPropertyChanged(nameof(CoKhachDangO));
        OnPropertyChanged(nameof(CoDatPhongSapToi));
    }

    private string? _maDaNap;
    private string? _tinhTrangDaNap;

    partial void OnPhongDaChonChanged(PhongDto? value)
    {
        OnPropertyChanged(nameof(ThongTinTinhTrang));
        OnPropertyChanged(nameof(CanLyDo));
        OnPropertyChanged(nameof(NhacLyDo));
        OnPropertyChanged(nameof(CoTheNhanTheoBooking));
        OnPropertyChanged(nameof(CoTheNhanVangLai));
        if (value is not null && value.MaPhong == _maDaNap && value.TinhTrang == _tinhTrangDaNap)
        {
            _ = TaiChiTietAsync(value);
            return;
        }
        _maDaNap = value?.MaPhong;
        _tinhTrangDaNap = value?.TinhTrang;
        ChiTiet = null;
        _ = TaiChiTietAsync(value);
        TrangThaiDuocPhep.Clear();
        foreach (var trangThai in value?.TinhTrang switch
        {
            "OC" => new[] { "OD" }, "OD" => string.IsNullOrEmpty(value.KhachHienTai) ? new[] { "OC", "VD" } : new[] { "OC" }, "VD" => new[] { "VC", "OOO" },
            "VC" => new[] { "VD", "OOO" }, "OOO" => new[] { "VD", "VC" }, _ => []
        }) if (CoTheKhoaMo || !LaKhoaMo(value?.TinhTrang, trangThai)) TrangThaiDuocPhep.Add(trangThai);
        TrangThaiMoi = TrangThaiDuocPhep.FirstOrDefault() ?? "";
        OnPropertyChanged(nameof(CoThaoTacDuocPhep));
        OnPropertyChanged(nameof(GoiYXacNhanDon));
        OnPropertyChanged(nameof(CoGoiYXacNhanDon));
    }

    [RelayCommand]
    private async Task TaiDuLieuAsync()
    {
        try
        {
            var ma = PhongDaChon?.MaPhong;
            _tatCa = await _api.GetRoomsAsync();
            CapNhatLuaChonLoc();
            DuLieuCu = false;
            CapNhatLuc = $"Cập nhật {DateTime.Now:HH:mm:ss}";
            TinhChiSo();
            AplBoLoc();
            if (ma is not null)
            {
                var moi = DanhSachPhong.FirstOrDefault(x => x.MaPhong == ma) ?? _tatCa.FirstOrDefault(x => x.MaPhong == ma);
                if (moi is not null) PhongDaChon = moi;
            }
        }
        catch (LoiYeuCauApi exception)
        {
            DuLieuCu = _tatCa.Count > 0;
            DatThongBao(DuLieuCu ? $"Không làm mới được sơ đồ ({exception.Message}). Đang hiển thị dữ liệu lúc {CapNhatLuc.Replace("Cập nhật ", "")}." : exception.Message, true);
        }
        catch (System.Net.Http.HttpRequestException)
        {
            DuLieuCu = _tatCa.Count > 0;
            DatThongBao("Mất kết nối tới máy chủ. Sơ đồ đang hiển thị dữ liệu cũ - bấm Tải lại khi có mạng.", true);
        }
    }

    private void TinhChiSo()
    {
        var tong = _tatCa.Count;
        int Dem(string tt) => _tatCa.Count(x => x.TinhTrang == tt);
        var vc = Dem("VC"); var vd = Dem("VD"); var oc = Dem("OC"); var od = Dem("OD"); var ooo = Dem("OOO");
                var canXuLy = _tatCa.Count(x => x.CoCanhBao);
        var nguyHiem = _tatCa.Count(x => x.LaNguyHiem);
        ChiSo.Clear();
        var daGiu = _tatCa.Count(x => x.DaGiuChoKhachDen);
        ChiSo.Add(new("TRỐNG, SẠCH", $"{vc}", $"{daGiu} đã giữ cho khách đến hôm nay → {vc - daGiu} bán được cho khách vãng lai", "SAN_SANG", "VC"));
        ChiSo.Add(new("TRỐNG, BẨN", $"{vd}", "chờ dọn phòng", "VD", "VD"));
        ChiSo.Add(new("CÓ KHÁCH", $"{oc + od}", $"{od} phòng cần dọn", "CO_KHACH", "CO_KHACH"));
        ChiSo.Add(new("BẢO TRÌ", $"{ooo}", ooo > 0 ? "đang khóa, không bán được" : "không có", "OOO", "OOO"));
        ChiSo.Add(new("CẦN XỬ LÝ", $"{canXuLy}", nguyHiem > 0 ? $"{nguyHiem} phòng ảnh hưởng khách sắp đến" : "phòng có cảnh báo", "CAN_XU_LY", "CAN_XU_LY"));
        TomTatHienThi = $"{tong} phòng = {vc} trống sạch ({vc - daGiu} bán được + {daGiu} đã giữ) + {vd} chờ dọn + {oc + od} có khách + {ooo} bảo trì";
    }

    private void CapNhatLuaChonLoc()
    {
        var chonTang = LocTang; var chonLoai = LocLoaiPhong;
        Tangs.Clear(); Tangs.Add(new("", "Tất cả tầng"));
        foreach (var t in _tatCa.Select(x => x.Tang).Distinct().OrderBy(x => x)) Tangs.Add(new(t.ToString(), $"Tầng {t}"));
        LoaiPhongs.Clear(); LoaiPhongs.Add(new("", "Tất cả loại phòng"));
        foreach (var l in _tatCa.Select(x => x.TenLoaiPhong).Distinct().OrderBy(x => x, StringComparer.CurrentCulture)) LoaiPhongs.Add(new(l, l));
        LocTang = Tangs.Any(x => x.Ma == chonTang) ? chonTang : "";
        LocLoaiPhong = LoaiPhongs.Any(x => x.Ma == chonLoai) ? chonLoai : "";
    }

    private void AplBoLoc()
    {
        IEnumerable<PhongDto> q = _tatCa;
        q = LocTinhTrang switch
        {
            "" => q,
            "CAN_XU_LY" => q.Where(x => x.CoCanhBao),
            "SAN_SANG" => q.Where(x => x.TinhTrang == "VC"),
            "CO_KHACH" => q.Where(x => x.TinhTrang is "OC" or "OD"),
            var tt => q.Where(x => x.TinhTrang == tt)
        };
        if (!string.IsNullOrEmpty(LocTang)) q = q.Where(x => x.Tang.ToString() == LocTang);
        if (!string.IsNullOrEmpty(LocLoaiPhong)) q = q.Where(x => x.TenLoaiPhong == LocLoaiPhong);
        q = LocBan switch
        {
            "BAN_DUOC" => q.Where(x => x.BanDuocNgay),
            "DA_GIU" => q.Where(x => x.DaGiuChoKhachDen),
            "KHONG_BAN" => q.Where(x => !x.BanDuocNgay && !x.DaGiuChoKhachDen),
            _ => q
        };
        q = LocKhach switch
        {
            "DANG_O" => q.Where(x => x.CoKhachDangO),
            "SAP_DEN" => q.Where(x => x.CoKhachSapDen),
            "KHONG_KHACH" => q.Where(x => !x.CoKhachDangO && !x.CoKhachSapDen),
            _ => q
        };
        if (!string.IsNullOrWhiteSpace(TuKhoa))
        {
            var k = VanBan.BoDau(TuKhoa.Trim());
            bool Khop(string? t) => !string.IsNullOrEmpty(t) && VanBan.BoDau(t).Contains(k, StringComparison.OrdinalIgnoreCase);
            q = q.Where(x => Khop(x.TenPhong) || Khop(x.KhachHienTai) || Khop(x.KhachSapDen) || Khop(x.TenLoaiPhong) || Khop(x.MaPhieuDatSapDen));
        }
        var ma = PhongDaChon?.MaPhong;
        DanhSachPhong.Clear();
        foreach (var p in q) DanhSachPhong.Add(p);
        SoHienThi = DanhSachPhong.Count == _tatCa.Count ? $"{_tatCa.Count} phòng" : $"Hiển thị {DanhSachPhong.Count} / {_tatCa.Count} phòng (đang lọc)";
        PhongTheoTang.Clear();
        foreach (var nhom in DanhSachPhong.GroupBy(x => x.Tang).OrderBy(x => x.Key))
            PhongTheoTang.Add(new TangPhongViewModel(nhom.Key, nhom.OrderBy(x => x.TenPhong).ToList(), _tatCa.Count(x => x.Tang == nhom.Key)));
        if (ma is not null)
        {
            var moi = DanhSachPhong.FirstOrDefault(x => x.MaPhong == ma);
            if (moi is not null && !ReferenceEquals(moi, PhongDaChon)) PhongDaChon = moi;
        }
    }

    private async Task TaiChiTietAsync(PhongDto? phong)
    {
        if (phong is null) return;
        var lan = ++_lanTaiChiTiet;
        try
        {
            var ct = await _api.GetChiTietPhongAsync(phong.MaPhong);
            if (lan == _lanTaiChiTiet && PhongDaChon?.MaPhong == phong.MaPhong) ChiTiet = ct;
        }
        catch (LoiYeuCauApi) {  }
        catch (System.Net.Http.HttpRequestException) { }
    }

    [RelayCommand] private void ChonPhong(PhongDto phong) => PhongDaChon = phong;
    [RelayCommand] private void LocNhanh(string loc) => LocTinhTrang = LocTinhTrang == loc ? "" : loc;
    [RelayCommand] private void XoaBoLoc() { LocTinhTrang = ""; TuKhoa = ""; LocTang = ""; LocLoaiPhong = ""; LocBan = ""; LocKhach = ""; }
    [RelayCommand]
    private void MoDatPhong()
    {
        var ma = ChiTiet?.KhachDangO?.MaPhieuDat ?? ChiTiet?.DatPhongSapToi.FirstOrDefault()?.MaPhieuDat;
        if (ma is not null && MoXuLy is not null) MoXuLy(new YeuCauMoManHinh("DAT_PHONG", MaPhieuDat: ma));
        else MoManHinh?.Invoke("DAT_PHONG");
    }

    [RelayCommand]
    private async Task CapNhatTrangThaiAsync()
    {
        if (DangLuu || !CoTheDoiTrangThai || PhongDaChon is null || string.IsNullOrEmpty(TrangThaiMoi)) return;
        var phong = PhongDaChon;
        var cu = phong.TinhTrang;
        var moi = TrangThaiMoi;
        if (moi == "OOO" && string.IsNullOrWhiteSpace(GhiChu)) { DatThongBao("Cần nhập lý do khi đưa phòng vào bảo trì / khóa phòng.", true); return; }
        if (moi == "VD" && cu == "VC" && string.IsNullOrWhiteSpace(GhiChu)) { DatThongBao("Cần nhập lý do khi đưa phòng đã dọn trở lại bẩn (VD: còn tóc trong phòng tắm).", true); return; }

        var canhBao = new List<string>();
        var dat = ChiTiet?.MaPhong == phong.MaPhong ? ChiTiet.DatPhongSapToi : [];
        if (moi == "OOO" && dat.Count > 0)
            canhBao.Add("Phòng đang được giữ cho các đặt phòng sau - khóa phòng sẽ khiến không nhận khách được:\n   • " + string.Join("\n   • ", dat.Take(3).Select(d => d.HienThi)) + "\n   Hãy đổi phòng cho khách trước khi khóa.");
        else if (moi == "OOO") canhBao.Add("Phòng sẽ ngừng bán cho tới khi được mở lại.");
        if (moi is "VD" && cu == "VC" && !string.IsNullOrEmpty(phong.KhachSapDen))
            canhBao.Add($"Phòng đã sẵn sàng đón khách {phong.KhachSapDen} (đón {phong.NgayDonSapDen:dd/MM}) - chuyển lại thành bẩn sẽ làm trễ việc nhận phòng.");
        if (canhBao.Count > 0 && !HopThoai.XacNhan("Xác nhận đổi trạng thái", $"Đổi phòng {phong.TenPhong}: {TrangThaiPhongConverterMoTa(cu)} → {TrangThaiPhongConverterMoTa(moi)}\n\n{string.Join("\n\n", canhBao)}\n\nTiếp tục?"))
            return;

        DangLuu = true;
        try
        {
            await _api.CapNhatTinhTrangPhongAsync(phong.MaPhong, moi, GhiChu, cu);
            GhiChu = "";
            DatThongBao($"Đã đổi phòng {phong.TenPhong} sang {TrangThaiPhongConverterMoTa(moi).ToLowerInvariant()}.", false);
            DangLuu = false;
            await TaiDuLieuAsync();
            PhongDaChon = DanhSachPhong.FirstOrDefault(x => x.MaPhong == phong.MaPhong) ?? _tatCa.FirstOrDefault(x => x.MaPhong == phong.MaPhong);
        }
        catch (LoiYeuCauApi exception)
        {
            DatThongBao(exception.Message, true);
            DangLuu = false;
            await TaiDuLieuAsync();
        }
        finally { DangLuu = false; }
    }

    private static string TrangThaiPhongConverterMoTa(string? tt) => HotelNoSQL.Desktop.Converters.TrangThaiPhongConverter.MoTa(tt);

    private void DatThongBao(string noiDung, bool laLoi)
    {
        ThongBao = noiDung;
        ThongBaoLaLoi = laLoi;
    }
}

public sealed record TangPhongViewModel(int Tang, IReadOnlyList<PhongDto> Phongs, int TongPhongTang = 0)
{
    public string TieuDe => TongPhongTang > Phongs.Count && TongPhongTang > 0
        ? $"Tầng {Tang}  ·  {Phongs.Count}/{TongPhongTang} phòng"
        : $"Tầng {Tang}  ·  {Phongs.Count} phòng"
          + (Phongs.Count(x => x.TinhTrang == "VC") is var sanSang and > 0 ? $"  ·  {sanSang} sẵn sàng" : "")
          + (Phongs.Count(x => x.TinhTrang is "VD" or "OD") is var ban and > 0 ? $"  ·  {ban} cần dọn" : "")
          + (Phongs.Count(x => x.TinhTrang == "OOO") is var bt and > 0 ? $"  ·  {bt} bảo trì" : "");
}
