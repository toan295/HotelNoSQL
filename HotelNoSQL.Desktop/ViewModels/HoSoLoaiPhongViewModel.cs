using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HotelNoSQL.Desktop.Services;

namespace HotelNoSQL.Desktop.ViewModels;

/// <summary>
/// Một dòng khóa–giá trị của attributes/policies. Kiểu Văn bản/Số/Có–Không sửa được; giá trị lồng nhau (object/mảng/null)
/// hiển thị chỉ đọc dạng JSON và được GIỮ NGUYÊN khi lưu (không làm mất dữ liệu cũ).
/// </summary>
public partial class DongThuocTinh : ObservableObject
{
    public const string KieuVanBan = "Văn bản";
    public const string KieuSo = "Số";
    public const string KieuCoKhong = "Có – Không";
    public static readonly string[] CacKieu = [KieuVanBan, KieuSo, KieuCoKhong];

    private readonly JsonNode? _jsonGoc;

    [ObservableProperty] private string khoa = "";
    [ObservableProperty] private string kieu = KieuVanBan;
    [ObservableProperty] private string gia = "";
    [ObservableProperty] private bool giaBool;

    public bool LaJson { get; }
    public bool KhongLaJson => !LaJson;
    public bool LaCoKhong => !LaJson && Kieu == KieuCoKhong;
    public bool LaGiaTuDo => !LaJson && Kieu != KieuCoKhong;

    public DongThuocTinh() { }

    public DongThuocTinh(string khoa, JsonNode? node)
    {
        Khoa = khoa;
        switch (node?.GetValueKind())
        {
            case JsonValueKind.String: Kieu = KieuVanBan; Gia = node!.GetValue<string>(); break;
            case JsonValueKind.Number: Kieu = KieuSo; Gia = node!.ToJsonString(); break;
            case JsonValueKind.True: Kieu = KieuCoKhong; GiaBool = true; break;
            case JsonValueKind.False: Kieu = KieuCoKhong; GiaBool = false; break;
            default:
                LaJson = true;
                _jsonGoc = node?.DeepClone();
                Gia = node?.ToJsonString() ?? "null";
                break;
        }
    }

    partial void OnKieuChanged(string? oldValue, string newValue)
    {
        if (LaJson) return;
        if (oldValue == KieuCoKhong && newValue != KieuCoKhong) Gia = GiaBool ? "true" : "false";
        else if (oldValue != KieuCoKhong && newValue == KieuCoKhong) GiaBool = Gia.Trim().ToLowerInvariant() is "true" or "có" or "co" or "1" or "yes";
        OnPropertyChanged(nameof(LaCoKhong));
        OnPropertyChanged(nameof(LaGiaTuDo));
    }

    /// <summary>Trả lỗi (tiếng Việt) nếu giá trị không hợp lệ cho kiểu đã chọn.</summary>
    public string? KiemTra()
    {
        if (LaJson || Kieu != KieuSo) return null;
        return TryParseSo(Gia, out _) ? null : $"Giá trị của \"{Khoa}\" phải là số.";
    }

    private static bool TryParseSo(string s, out decimal v)
        => decimal.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);

    public JsonNode? ToNode()
    {
        if (LaJson) return _jsonGoc?.DeepClone();
        switch (Kieu)
        {
            case KieuCoKhong: return JsonValue.Create(GiaBool);
            case KieuSo:
                TryParseSo(Gia, out var d);
                return d == decimal.Truncate(d) && Math.Abs(d) < long.MaxValue ? JsonValue.Create((long)d) : JsonValue.Create(d);
            default: return JsonValue.Create(Gia);
        }
    }
}

public partial class HoSoLoaiPhongViewModel : TabMongoViewModel
{
    private readonly ApiClient _api;
    private readonly Dictionary<string, string> _tenLoai = new();
    private List<string> _anhGoc = [];
    private bool _khoiTao = true;
    private int _lanTai;

    public override string TieuDe => "Hồ sơ loại phòng";
    public override string MaTuDong => "TabHoSo";

    public ObservableCollection<LuaChon> CacLoai { get; } = [];
    public ObservableCollection<string> TienNghi { get; } = [];
    public ObservableCollection<DongThuocTinh> ThuocTinh { get; } = [];
    public ObservableCollection<DongThuocTinh> ChinhSach { get; } = [];
    public IReadOnlyList<string> CacKieu => DongThuocTinh.CacKieu;

    [ObservableProperty] private string maLoai = "";
    [ObservableProperty] private string ten = "";
    [ObservableProperty] private string moTaVi = "";
    [ObservableProperty] private string moTaEn = "";
    [ObservableProperty] private string tienNghiMoi = "";
    [ObservableProperty] private string? tienNghiChon;
    [ObservableProperty] private DongThuocTinh? thuocTinhChon;
    [ObservableProperty] private DongThuocTinh? chinhSachChon;
    [ObservableProperty] private bool chuaCoHoSo;
    [ObservableProperty] private bool daTai;
    [ObservableProperty] private string capNhatLuc = "";

    public bool CoTheLuu => DaTai && !DangTai;

    public HoSoLoaiPhongViewModel(ApiClient api)
    {
        _api = api;
        _ = KhoiTaoAsync();
    }

    protected override void KhiDangTaiDoi() => OnPropertyChanged(nameof(CoTheLuu));
    partial void OnDaTaiChanged(bool value) => OnPropertyChanged(nameof(CoTheLuu));
    partial void OnMaLoaiChanged(string value) { if (!_khoiTao && !string.IsNullOrEmpty(value)) _ = TaiAsync(); }

    private async Task KhoiTaoAsync()
    {
        DangTai = true;
        try
        {
            foreach (var l in await _api.GetRoomTypesAsync())
            {
                _tenLoai[l.MaLoai] = l.TenLoai;
                CacLoai.Add(new(l.MaLoai, $"{l.MaLoai} · {l.TenLoai}"));
            }
        }
        catch (Exception ex) when (ex is LoiYeuCauApi or System.Net.Http.HttpRequestException or TaskCanceledException) { BaoLoi(ex); }
        finally { DangTai = false; }
        _khoiTao = false;
        if (CacLoai.Count > 0) MaLoai = CacLoai[0].Ma; // kích hoạt tải hồ sơ
    }

    [RelayCommand]
    public async Task TaiAsync()
    {
        if (string.IsNullOrEmpty(MaLoai)) return;
        var lan = ++_lanTai;
        var ma = MaLoai;
        Bao("");
        HoSoLoaiPhongDto? hs = null;
        var ok = await ChayAsync(async () => hs = await _api.GetHoSoLoaiPhongAsync(ma));
        if (lan != _lanTai) return;
        if (!ok) { DaTai = false; return; }
        DoVaoForm(ma, hs);
    }

    private void DoVaoForm(string ma, HoSoLoaiPhongDto? hs)
    {
        ChuaCoHoSo = hs is null;
        Ten = hs?.Name is { Length: > 0 } n ? n : _tenLoai.GetValueOrDefault(ma, ma);
        MoTaVi = hs?.Description.Vi ?? "";
        MoTaEn = hs?.Description.En ?? "";
        _anhGoc = hs?.Images.ToList() ?? [];
        TienNghi.Clear(); foreach (var t in hs?.Amenities ?? []) TienNghi.Add(t);
        ThuocTinh.Clear(); foreach (var kv in hs?.Attributes ?? new JsonObject()) ThuocTinh.Add(new DongThuocTinh(kv.Key, kv.Value));
        ChinhSach.Clear(); foreach (var kv in hs?.Policies ?? new JsonObject()) ChinhSach.Add(new DongThuocTinh(kv.Key, kv.Value));
        CapNhatLuc = hs is null ? "" : "Cập nhật lần cuối: " + DateTime.SpecifyKind(hs.UpdatedAt, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm");
        DaTai = true;
        Bao(hs is null ? "Chưa có hồ sơ cho loại phòng này, sẽ tạo mới khi lưu." : "");
    }

    [RelayCommand]
    private void ThemTienNghi()
    {
        var t = TienNghiMoi.Trim();
        if (t.Length == 0) return;
        if (TienNghi.Any(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase))) { Bao($"Tiện nghi \"{t}\" đã có trong danh sách.", true); return; }
        TienNghi.Add(t);
        TienNghiMoi = "";
        Bao("");
    }

    [RelayCommand]
    private void XoaTienNghi()
    {
        if (TienNghiChon is null) { Bao("Hãy chọn một tiện nghi để xóa.", true); return; }
        TienNghi.Remove(TienNghiChon);
    }

    [RelayCommand] private void ThemThuocTinh() { var d = new DongThuocTinh(); ThuocTinh.Add(d); ThuocTinhChon = d; }
    [RelayCommand] private void XoaThuocTinh() { if (ThuocTinhChon is { } d) ThuocTinh.Remove(d); else Bao("Hãy chọn một dòng đặc điểm để xóa.", true); }
    [RelayCommand] private void ThemChinhSach() { var d = new DongThuocTinh(); ChinhSach.Add(d); ChinhSachChon = d; }
    [RelayCommand] private void XoaChinhSach() { if (ChinhSachChon is { } d) ChinhSach.Remove(d); else Bao("Hãy chọn một dòng chính sách để xóa.", true); }

    [RelayCommand]
    private async Task HoanTacAsync()
    {
        await TaiAsync();
        if (DaTai) Bao("Đã tải lại hồ sơ từ MongoDB, bỏ các thay đổi chưa lưu.");
    }

    private static string? GomDong(IEnumerable<DongThuocTinh> dong, string nhan, out JsonObject kq)
    {
        kq = new JsonObject();
        foreach (var d in dong)
        {
            var khoa = d.Khoa.Trim();
            if (khoa.Length == 0) return $"{nhan}: có dòng chưa nhập khóa.";
            if (kq.ContainsKey(khoa)) return $"{nhan}: khóa \"{khoa}\" bị trùng.";
            if (d.KiemTra() is { } loi) return $"{nhan}: {loi}";
            kq[khoa] = d.ToNode();
        }
        return null;
    }

    [RelayCommand]
    private async Task LuuAsync()
    {
        if (!CoTheLuu) return;
        if (string.IsNullOrWhiteSpace(Ten)) { Bao("Tên hồ sơ là bắt buộc.", true); return; }
        if (GomDong(ThuocTinh, "Đặc điểm", out var thuocTinh) is { } l1) { Bao(l1, true); return; }
        if (GomDong(ChinhSach, "Chính sách", out var chinhSach) is { } l2) { Bao(l2, true); return; }
        var yc = new YeuCauHoSoLoaiPhong
        {
            Name = Ten.Trim(),
            Description = new MoTaHoSoDto { Vi = string.IsNullOrWhiteSpace(MoTaVi) ? null : MoTaVi.Trim(), En = string.IsNullOrWhiteSpace(MoTaEn) ? null : MoTaEn.Trim() },
            Amenities = TienNghi.ToList(),
            Attributes = thuocTinh,
            Images = _anhGoc.ToList(),   // API thay thế cả hồ sơ → giữ nguyên danh sách ảnh cũ
            Policies = chinhSach
        };
        var ma = MaLoai;
        HoSoLoaiPhongDto? kq = null;
        if (!await ChayAsync(async () => kq = await _api.LuuHoSoLoaiPhongAsync(ma, yc))) return;
        if (ma == MaLoai && kq is not null) DoVaoForm(ma, kq);
        Bao($"Đã lưu hồ sơ loại phòng {ma}. Trang chi tiết loại phòng trên web sẽ hiện nội dung mới.");
    }
}
