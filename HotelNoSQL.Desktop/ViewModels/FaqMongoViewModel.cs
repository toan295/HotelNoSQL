using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HotelNoSQL.Desktop.Services;

namespace HotelNoSQL.Desktop.ViewModels;

public sealed class DongFaq
{
    public DongFaq(FaqMongoDto d)
    {
        Dto = d;
        TraLoiNgan = d.Answer.Replace("\r", " ").Replace("\n", " ");
        if (TraLoiNgan.Length > 80) TraLoiNgan = TraLoiNgan[..79] + "…";
        TuKhoa = string.Join(", ", d.Keywords);
    }

    public FaqMongoDto Dto { get; }
    public string Id => Dto.Id;
    public string Nhom => Dto.Category;
    public string CauHoi => Dto.Question;
    public string TraLoiNgan { get; }
    public string TuKhoa { get; }
    public string HienThi => Dto.IsActive ? "Hiện" : "Đang ẩn";
}

public partial class FaqMongoViewModel : TabMongoViewModel
{
    public const int KichThuocTrang = 12;
    private readonly ApiClient _api;
    private int _lanTai;
    private bool _dangDoForm;

    public override string TieuDe => "Câu hỏi thường gặp";
    public override string MaTuDong => "TabFaq";

    public ObservableCollection<DongFaq> Dong { get; } = [];
    public ObservableCollection<string> CacNhom { get; } = ["", "chinh-sach", "thanh-toan", "dich-vu", "chatbot-sql"];

    [ObservableProperty] private string nhomLoc = "";
    [ObservableProperty] private string tuKhoaTim = "";
    [ObservableProperty] private int trang = 1;
    [ObservableProperty] private long tongSo;
    [ObservableProperty] private DongFaq? chon;

    // Form
    [ObservableProperty] private string? idDangSua;
    [ObservableProperty] private string nhom = "";
    [ObservableProperty] private string cauHoi = "";
    [ObservableProperty] private string traLoi = "";
    [ObservableProperty] private string tuKhoa = "";
    [ObservableProperty] private bool dangHienThi = true;
    [ObservableProperty] private string ketQuaNhap = "";

    public string TieuDeForm => IdDangSua is null ? "Thêm câu hỏi mới" : "Sửa câu hỏi";
    public int TongTrang => Math.Max(1, (int)Math.Ceiling(TongSo / (double)KichThuocTrang));
    public string TomTatTrang => TongSo == 0 ? "Không có câu hỏi nào" : $"Trang {Trang}/{TongTrang} · {TongSo} câu hỏi";
    public bool CoTheTrangTruoc => Trang > 1 && !DangTai;
    public bool CoTheTrangSau => Trang < TongTrang && !DangTai;
    public bool CoTheXoa => IdDangSua is not null && !DangTai;
    public bool KhongCoDong => Dong.Count == 0 && !DangTai;

    public FaqMongoViewModel(ApiClient api)
    {
        _api = api;
        _ = TaiAsync(true);
    }

    partial void OnIdDangSuaChanged(string? value) { OnPropertyChanged(nameof(TieuDeForm)); OnPropertyChanged(nameof(CoTheXoa)); }
    protected override void KhiDangTaiDoi() { OnPropertyChanged(nameof(CoTheXoa)); OnPropertyChanged(nameof(CoTheTrangTruoc)); OnPropertyChanged(nameof(CoTheTrangSau)); OnPropertyChanged(nameof(KhongCoDong)); }
    partial void OnTongSoChanged(long value) { OnPropertyChanged(nameof(TongTrang)); OnPropertyChanged(nameof(TomTatTrang)); OnPropertyChanged(nameof(CoTheTrangSau)); OnPropertyChanged(nameof(CoTheTrangTruoc)); }
    partial void OnTrangChanged(int value) { OnPropertyChanged(nameof(TomTatTrang)); }
    partial void OnNhomLocChanged(string value) { if (!_dangDoForm) _ = TaiAsync(true); }

    partial void OnChonChanged(DongFaq? value)
    {
        if (value is null) return;
        _dangDoForm = true;
        IdDangSua = value.Id;
        Nhom = value.Nhom; CauHoi = value.CauHoi; TraLoi = value.Dto.Answer; TuKhoa = value.TuKhoa; DangHienThi = value.Dto.IsActive;
        _dangDoForm = false;
    }

    private async Task TaiAsync(bool veTrangDau, bool giuThongBao = false)
    {
        if (veTrangDau) Trang = 1;
        var lan = ++_lanTai;
        if (!giuThongBao) Bao("");
        TrangFaqDto? dto = null;
        var ok = await ChayAsync(async () => dto = await _api.GetFaqQuanTriAsync(NhomLoc, TuKhoaTim, Trang, KichThuocTrang));
        if (lan != _lanTai) return;
        Dong.Clear();
        if (ok && dto is not null)
        {
            foreach (var d in dto.Items)
            {
                Dong.Add(new DongFaq(d));
                if (!string.IsNullOrWhiteSpace(d.Category) && !CacNhom.Contains(d.Category)) CacNhom.Add(d.Category);
            }
            TongSo = dto.Total;
            if (Dong.Count == 0 && Trang > 1 && TongSo > 0) { Trang = TongTrang; await TaiAsync(false, true); return; }
        }
        else TongSo = 0;
        OnPropertyChanged(nameof(KhongCoDong));
        OnPropertyChanged(nameof(TomTatTrang));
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
        IdDangSua = null; Nhom = NhomLoc; CauHoi = ""; TraLoi = ""; TuKhoa = ""; DangHienThi = true;
        _dangDoForm = false;
        Bao("");
    }

    private static List<string> TachTuKhoa(string s)
        => s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Kiểm tra phía client (API vẫn là nơi quyết định).</summary>
    private string? KiemTraForm()
    {
        if (string.IsNullOrWhiteSpace(CauHoi)) return "Câu hỏi là bắt buộc.";
        if (CauHoi.Trim().Length > 300) return "Câu hỏi tối đa 300 ký tự.";
        if (string.IsNullOrWhiteSpace(TraLoi)) return "Câu trả lời là bắt buộc.";
        if (TraLoi.Trim().Length > 3000) return "Câu trả lời tối đa 3000 ký tự.";
        return null;
    }

    [RelayCommand]
    private async Task LuuAsync()
    {
        if (KiemTraForm() is { } loi) { Bao(loi, true); return; }
        var yc = new YeuCauFaqMongo { Category = Nhom.Trim(), Question = CauHoi.Trim(), Answer = TraLoi.Trim(), Keywords = TachTuKhoa(TuKhoa), IsActive = DangHienThi };
        var them = IdDangSua is null;
        FaqMongoDto? kq = null;
        if (!await ChayAsync(async () => kq = them ? await _api.TaoFaqAsync(yc) : await _api.SuaFaqAsync(IdDangSua!, yc))) return;
        Bao(them ? "Đã thêm câu hỏi." : "Đã lưu thay đổi.");
        await TaiAsync(false, true);
        if (kq is not null)
        {
            var dong = Dong.FirstOrDefault(x => x.Id == kq.Id);
            if (dong is not null) Chon = dong; else { _dangDoForm = true; IdDangSua = kq.Id; _dangDoForm = false; }
        }
    }

    [RelayCommand]
    private async Task XoaAsync()
    {
        if (IdDangSua is null) { Bao("Hãy chọn một câu hỏi để xóa.", true); return; }
        if (!HopThoai.XacNhan("Xóa câu hỏi", $"Xóa câu hỏi \"{RutGon(CauHoi, 80)}\"? Không thể hoàn tác.")) return;
        var id = IdDangSua;
        if (!await ChayAsync(() => _api.XoaFaqAsync(id))) return;
        ThemMoi();
        Bao("Đã xóa câu hỏi.");
        await TaiAsync(false, true);
    }

    [RelayCommand]
    private async Task NhapTuSqlAsync()
    {
        KetQuaNhap = "";
        KetQuaNhapFaqDto? kq = null;
        if (!await ChayAsync(async () => kq = await _api.NhapFaqTuSqlAsync())) return;
        KetQuaNhap = $"Đã nhập {kq!.Imported} câu, bỏ qua {kq.Skipped} câu đã có.";
        Bao(KetQuaNhap);
        await TaiAsync(false, true);
    }
}
