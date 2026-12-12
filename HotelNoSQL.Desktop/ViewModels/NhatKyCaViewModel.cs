using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HotelNoSQL.Desktop.Services;

namespace HotelNoSQL.Desktop.ViewModels;

public sealed class DongNhatKyCa
{
    public DongNhatKyCa(NhatKyCaDto d)
    {
        Dto = d;
        var chuaXuLy = d.Issues.Count(x => !x.Resolved);
        SuCo = d.Issues.Count == 0 ? "Không" : $"{d.Issues.Count} (chưa xử lý: {chuaXuLy})";
        TomTatNgan = d.Summary.Replace("\r", " ").Replace("\n", " ");
        if (TomTatNgan.Length > 80) TomTatNgan = TomTatNgan[..79] + "…";
        Ngay = DateTime.TryParseExact(d.Date, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var n) ? n.ToString("dd/MM/yyyy") : d.Date;
    }

    public NhatKyCaDto Dto { get; }
    public string Id => Dto.Id;
    public string Ngay { get; }
    public string Ca => NhatKyCaViewModel.TenCa(Dto.Shift);
    public string TacGia => Dto.AuthorUserName;
    public string TomTatNgan { get; }
    public string SuCo { get; }
}

/// <summary>Một sự cố trong form ca (phòng, mô tả, đã xử lý?).</summary>
public partial class DongSuCo : ObservableObject
{
    [ObservableProperty] private string phong = "";
    [ObservableProperty] private string moTa = "";
    [ObservableProperty] private bool daXuLy;
}

public partial class NhatKyCaViewModel : TabMongoViewModel
{
    public const int KichThuocTrang = 10;
    private readonly ApiClient _api;
    private int _lanTai;
    private bool _dangDoForm;
    private bool _khoiTao = true;

    public override string TieuDe => "Nhật ký ca";
    public override string MaTuDong => "TabNhatKyCa";

    public static string TenCa(string ma) => ma switch { "SANG" => "Sáng", "CHIEU" => "Chiều", "DEM" => "Đêm", _ => ma };

    public IReadOnlyList<LuaChon> CacCaLoc { get; } = [new("", "Tất cả ca"), new("SANG", "Sáng"), new("CHIEU", "Chiều"), new("DEM", "Đêm")];
    public IReadOnlyList<LuaChon> CacCa { get; } = [new("SANG", "Sáng"), new("CHIEU", "Chiều"), new("DEM", "Đêm")];

    public ObservableCollection<DongNhatKyCa> Dong { get; } = [];
    public ObservableCollection<DongSuCo> SuCo { get; } = [];

    [ObservableProperty] private DateTime? tuNgay = DateTime.Today.AddDays(-30);
    [ObservableProperty] private DateTime? denNgay = DateTime.Today;
    [ObservableProperty] private string caLoc = "";
    [ObservableProperty] private int trang = 1;
    [ObservableProperty] private long tongSo;
    [ObservableProperty] private DongNhatKyCa? chon;
    [ObservableProperty] private DongSuCo? suCoChon;

    // Form
    [ObservableProperty] private string? idDangSua;
    [ObservableProperty] private DateTime? ngay = DateTime.Today;
    [ObservableProperty] private string ca = "SANG";
    [ObservableProperty] private string tomTat = "";
    [ObservableProperty] private string ghiChuBanGiao = "";
    [ObservableProperty] private string tacGia = "";

    // Thống kê
    [ObservableProperty] private string soCaSang = "0";
    [ObservableProperty] private string soCaChieu = "0";
    [ObservableProperty] private string soCaDem = "0";
    [ObservableProperty] private string suCoChuaXuLy = "0";
    [ObservableProperty] private string tongSuCo = "0";
    [ObservableProperty] private string thongBaoThongKe = "";

    public string TieuDeForm => IdDangSua is null ? "Thêm nhật ký ca mới" : "Sửa nhật ký ca";
    public bool CoTacGia => IdDangSua is not null;
    public int TongTrang => Math.Max(1, (int)Math.Ceiling(TongSo / (double)KichThuocTrang));
    public string TomTatTrang => TongSo == 0 ? "Không có nhật ký ca nào" : $"Trang {Trang}/{TongTrang} · {TongSo} ca";
    public bool CoTheTrangTruoc => Trang > 1 && !DangTai;
    public bool CoTheTrangSau => Trang < TongTrang && !DangTai;
    public bool CoTheXoa => IdDangSua is not null && !DangTai;
    public bool KhongCoDong => Dong.Count == 0 && !DangTai;

    public NhatKyCaViewModel(ApiClient api)
    {
        _api = api;
        _khoiTao = false;
        _ = TaiAsync(true);
    }

    partial void OnIdDangSuaChanged(string? value) { OnPropertyChanged(nameof(TieuDeForm)); OnPropertyChanged(nameof(CoTacGia)); OnPropertyChanged(nameof(CoTheXoa)); }
    protected override void KhiDangTaiDoi() { OnPropertyChanged(nameof(CoTheXoa)); OnPropertyChanged(nameof(CoTheTrangTruoc)); OnPropertyChanged(nameof(CoTheTrangSau)); OnPropertyChanged(nameof(KhongCoDong)); }
    partial void OnTongSoChanged(long value) { OnPropertyChanged(nameof(TongTrang)); OnPropertyChanged(nameof(TomTatTrang)); OnPropertyChanged(nameof(CoTheTrangSau)); OnPropertyChanged(nameof(CoTheTrangTruoc)); }
    partial void OnTrangChanged(int value) => OnPropertyChanged(nameof(TomTatTrang));
    partial void OnCaLocChanged(string value) { if (!_khoiTao && !_dangDoForm) _ = TaiAsync(true); }

    partial void OnChonChanged(DongNhatKyCa? value)
    {
        if (value is null) return;
        _dangDoForm = true;
        var d = value.Dto;
        IdDangSua = d.Id;
        Ngay = DateTime.TryParseExact(d.Date, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var n) ? n : null;
        Ca = d.Shift; TomTat = d.Summary; GhiChuBanGiao = d.HandoverNotes ?? ""; TacGia = d.AuthorUserName;
        SuCo.Clear();
        foreach (var s in d.Issues) SuCo.Add(new DongSuCo { Phong = s.Room ?? "", MoTa = s.Description, DaXuLy = s.Resolved });
        _dangDoForm = false;
    }

    private async Task TaiAsync(bool veTrangDau, bool giuThongBao = false)
    {
        if (veTrangDau) Trang = 1;
        var lan = ++_lanTai;
        if (!giuThongBao) Bao("");
        if (TuNgay is { } t && DenNgay is { } d && t > d) { Bao("Từ ngày phải trước hoặc bằng đến ngày.", true); return; }
        TrangNhatKyCaDto? dto = null;
        var ok = await ChayAsync(async () => dto = await _api.GetNhatKyCaAsync(TuNgay, DenNgay, CaLoc, Trang, KichThuocTrang));
        if (lan != _lanTai) return;
        Dong.Clear();
        if (ok && dto is not null)
        {
            foreach (var x in dto.Items) Dong.Add(new DongNhatKyCa(x));
            TongSo = dto.Total;
            if (Dong.Count == 0 && Trang > 1 && TongSo > 0) { Trang = TongTrang; await TaiAsync(false, true); return; }
        }
        else TongSo = 0;
        OnPropertyChanged(nameof(KhongCoDong));
        OnPropertyChanged(nameof(TomTatTrang));
        await TaiThongKeAsync();
    }

    private async Task TaiThongKeAsync()
    {
        try
        {
            var s = await _api.GetThongKeCaAsync(TuNgay, DenNgay);
            SoCaSang = s.ShiftCounts.GetValueOrDefault("SANG").ToString();
            SoCaChieu = s.ShiftCounts.GetValueOrDefault("CHIEU").ToString();
            SoCaDem = s.ShiftCounts.GetValueOrDefault("DEM").ToString();
            SuCoChuaXuLy = s.UnresolvedIssues.ToString();
            TongSuCo = s.TotalIssues.ToString();
            ThongBaoThongKe = "";
        }
        catch (LoiYeuCauApi ex) { ThongBaoThongKe = ApiClient.LaMongoTat(ex) ? "Không có thống kê vì MongoDB đang tắt." : ex.Message; }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException) { ThongBaoThongKe = "Không tải được thống kê."; }
    }

    [RelayCommand] private Task LocAsync() => TaiAsync(true);
    [RelayCommand] private Task LamMoiAsync() => TaiAsync(false);
    [RelayCommand] private Task TrangTruocAsync() { if (CoTheTrangTruoc) { Trang--; return TaiAsync(false); } return Task.CompletedTask; }
    [RelayCommand] private Task TrangSauAsync() { if (CoTheTrangSau) { Trang++; return TaiAsync(false); } return Task.CompletedTask; }

    [RelayCommand]
    private void ThemMoi()
    {
        _dangDoForm = true;
        Chon = null;
        IdDangSua = null; Ngay = DateTime.Today; Ca = "SANG"; TomTat = ""; GhiChuBanGiao = ""; TacGia = "";
        SuCo.Clear();
        _dangDoForm = false;
        Bao("");
    }

    [RelayCommand] private void ThemSuCo() { var s = new DongSuCo(); SuCo.Add(s); SuCoChon = s; }
    [RelayCommand] private void XoaSuCo() { if (SuCoChon is { } s) SuCo.Remove(s); else Bao("Hãy chọn một sự cố để xóa.", true); }

    private string? KiemTraForm()
    {
        if (Ngay is null) return "Hãy chọn ngày của ca.";
        if (!CacCa.Any(x => x.Ma == Ca)) return "Hãy chọn ca Sáng, Chiều hoặc Đêm.";
        if (string.IsNullOrWhiteSpace(TomTat)) return "Tóm tắt ca là bắt buộc.";
        if (TomTat.Trim().Length > 2000) return "Tóm tắt tối đa 2000 ký tự.";
        return null;
    }

    [RelayCommand]
    private async Task LuuAsync()
    {
        if (KiemTraForm() is { } loi) { Bao(loi, true); return; }
        var yc = new YeuCauNhatKyCa
        {
            Date = Ngay!.Value.ToString("yyyy-MM-dd"), Shift = Ca, Summary = TomTat.Trim(),
            HandoverNotes = string.IsNullOrWhiteSpace(GhiChuBanGiao) ? null : GhiChuBanGiao.Trim(),
            // Dòng sự cố để trống mô tả bị bỏ qua (API cũng bỏ).
            Issues = SuCo.Where(x => !string.IsNullOrWhiteSpace(x.MoTa))
                .Select(x => new SuCoCaDto { Room = string.IsNullOrWhiteSpace(x.Phong) ? null : x.Phong.Trim(), Description = x.MoTa.Trim(), Resolved = x.DaXuLy }).ToList()
        };
        var them = IdDangSua is null;
        NhatKyCaDto? kq = null;
        if (!await ChayAsync(async () => kq = them ? await _api.TaoNhatKyCaAsync(yc) : await _api.SuaNhatKyCaAsync(IdDangSua!, yc))) return;
        Bao(them ? "Đã thêm nhật ký ca." : "Đã lưu thay đổi.");
        await TaiAsync(false, true);
        if (kq is not null)
        {
            var dong = Dong.FirstOrDefault(x => x.Id == kq.Id);
            if (dong is not null) { Chon = null; Chon = dong; }
            else { _dangDoForm = true; IdDangSua = kq.Id; TacGia = kq.AuthorUserName; _dangDoForm = false; }
        }
    }

    [RelayCommand]
    private async Task XoaAsync()
    {
        if (IdDangSua is null) { Bao("Hãy chọn một nhật ký ca để xóa.", true); return; }
        if (!HopThoai.XacNhan("Xóa nhật ký ca", $"Xóa nhật ký ca {TenCa(Ca)} ngày {Ngay:dd/MM/yyyy}? Không thể hoàn tác.")) return;
        var id = IdDangSua;
        if (!await ChayAsync(() => _api.XoaNhatKyCaAsync(id))) return;
        ThemMoi();
        Bao("Đã xóa nhật ký ca.");
        await TaiAsync(false, true);
    }
}
