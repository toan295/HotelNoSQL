using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HotelNoSQL.Desktop.Services;

namespace HotelNoSQL.Desktop.ViewModels;

/// <summary>Một dòng trong lưới duyệt đánh giá.</summary>
public sealed class DongDanhGia
{
    public DongDanhGia(DanhGiaQuanTriDto d, string tenLoai)
    {
        Dto = d;
        ThoiGian = DateTime.SpecifyKind(d.CreatedAt, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm");
        LoaiPhong = string.IsNullOrEmpty(tenLoai) ? d.RoomTypeId : $"{d.RoomTypeId} · {tenLoai}";
        Sao = $"{d.Rating}/5";
        NhanXet = d.Comment ?? "";
        NhanXetNgan = NhanXet.Replace("\r", " ").Replace("\n", " ");
        if (NhanXetNgan.Length > 70) NhanXetNgan = NhanXetNgan[..69] + "…";
        DaAn = d.Status == "hidden";
        TrangThai = DaAn ? "Đã ẩn" : "Đang hiển thị";
        NguoiAn = DaAn ? $"{d.StatusChangedBy ?? "—"}: {d.StatusReason ?? "(không ghi lý do)"}" : "";
        Nguon = d.IsSeed ? "mẫu" : "";
    }

    public DanhGiaQuanTriDto Dto { get; }
    public string Id => Dto.Id;
    public string ThoiGian { get; }
    public string Khach => Dto.GuestName;
    public string LoaiPhong { get; }
    public string Sao { get; }
    public string NhanXet { get; }
    public string NhanXetNgan { get; }
    public bool DaAn { get; }
    public string TrangThai { get; }
    public string NguoiAn { get; }
    public string Nguon { get; }
}

public sealed record DongThongKeDanhGia(string LoaiPhong, string Diem, string SoDanhGia);

public partial class DuyetDanhGiaViewModel : TabMongoViewModel
{
    public const int KichThuocTrang = 15;
    private readonly ApiClient _api;
    private readonly Dictionary<string, string> _tenLoai = new();
    private bool _khoiTao = true;
    private int _lanTai;

    public override string TieuDe => "Duyệt đánh giá";
    public override string MaTuDong => "TabDuyetDanhGia";

    public ObservableCollection<LuaChon> CacLoai { get; } = [new("", "Tất cả loại phòng")];
    public IReadOnlyList<LuaChon> CacTrangThai { get; } = [new("", "Tất cả"), new("visible", "Đang hiển thị"), new("hidden", "Đã ẩn")];
    public IReadOnlyList<LuaChon> CacMucSao { get; } = [new("0", "Mọi số sao"), new("5", "Từ 5 sao"), new("4", "Từ 4 sao"), new("3", "Từ 3 sao"), new("2", "Từ 2 sao")];
    public IReadOnlyList<LuaChon> CacSapXep { get; } = [new("newest", "Mới nhất"), new("oldest", "Cũ nhất"), new("highest", "Sao cao → thấp"), new("lowest", "Sao thấp → cao")];

    public ObservableCollection<DongDanhGia> Dong { get; } = [];
    public ObservableCollection<DongThongKeDanhGia> ThongKe { get; } = [];

    [ObservableProperty] private string maLoaiLoc = "";
    [ObservableProperty] private string trangThaiLoc = "";
    [ObservableProperty] private string saoLoc = "0";
    [ObservableProperty] private string sapXep = "newest";
    [ObservableProperty] private string tuKhoa = "";
    [ObservableProperty] private int trang = 1;
    [ObservableProperty] private long tongSo;
    [ObservableProperty] private DongDanhGia? chon;
    [ObservableProperty] private bool dangNhapLyDo;
    [ObservableProperty] private string lyDoAn = "";
    [ObservableProperty] private string thongBaoThongKe = "";

    public int TongTrang => Math.Max(1, (int)Math.Ceiling(TongSo / (double)KichThuocTrang));
    public string TomTatTrang => TongSo == 0 ? "Không có đánh giá nào" : $"Trang {Trang}/{TongTrang} · {TongSo} đánh giá";
    public bool CoTheAn => Chon is { DaAn: false } && !DangNhapLyDo && !DangTai;
    public bool CoTheHien => Chon is { DaAn: true } && !DangNhapLyDo && !DangTai;
    public bool CoTheXoa => Chon is not null && !DangNhapLyDo && !DangTai;
    public bool KhongCoDong => Dong.Count == 0 && !DangTai;

    public DuyetDanhGiaViewModel(ApiClient api)
    {
        _api = api;
        _ = KhoiTaoAsync();
    }

    private async Task KhoiTaoAsync()
    {
        try
        {
            foreach (var l in await _api.GetRoomTypesAsync())
            {
                _tenLoai[l.MaLoai] = l.TenLoai;
                CacLoai.Add(new(l.MaLoai, $"{l.MaLoai} · {l.TenLoai}"));
            }
        }
        catch (Exception ex) when (ex is LoiYeuCauApi or System.Net.Http.HttpRequestException or TaskCanceledException) { /* lỗi sẽ hiện ở lần tải danh sách */ }
        _khoiTao = false;
        await TaiAsync(true);
    }

    partial void OnMaLoaiLocChanged(string value) => LocDoi();
    partial void OnTrangThaiLocChanged(string value) => LocDoi();
    partial void OnSaoLocChanged(string value) => LocDoi();
    partial void OnSapXepChanged(string value) => LocDoi();
    private void LocDoi() { if (!_khoiTao) _ = TaiAsync(true); }

    partial void OnTrangChanged(int value) { OnPropertyChanged(nameof(TomTatTrang)); }
    partial void OnTongSoChanged(long value) { OnPropertyChanged(nameof(TongTrang)); OnPropertyChanged(nameof(TomTatTrang)); OnPropertyChanged(nameof(CoTheTrangSau)); OnPropertyChanged(nameof(CoTheTrangTruoc)); }
    partial void OnChonChanged(DongDanhGia? value) { CapNhatNut(); if (value is null) { DangNhapLyDo = false; } }
    partial void OnDangNhapLyDoChanged(bool value) => CapNhatNut();
    protected override void KhiDangTaiDoi() { CapNhatNut(); OnPropertyChanged(nameof(KhongCoDong)); }

    public bool CoTheTrangTruoc => Trang > 1 && !DangTai;
    public bool CoTheTrangSau => Trang < TongTrang && !DangTai;

    private void CapNhatNut()
    {
        OnPropertyChanged(nameof(CoTheAn)); OnPropertyChanged(nameof(CoTheHien)); OnPropertyChanged(nameof(CoTheXoa));
        OnPropertyChanged(nameof(CoTheTrangTruoc)); OnPropertyChanged(nameof(CoTheTrangSau));
    }

    private async Task TaiAsync(bool veTrangDau, bool giuThongBao = false)
    {
        if (veTrangDau) Trang = 1;
        var lan = ++_lanTai;
        if (!giuThongBao) Bao("");
        DangNhapLyDo = false;
        TrangDanhGiaQuanTriDto? trangDto = null;
        var ok = await ChayAsync(async () =>
            trangDto = await _api.GetDanhGiaQuanTriAsync(TrangThaiLoc, MaLoaiLoc, int.TryParse(SaoLoc, out var s) ? s : 0, TuKhoa, SapXep, Trang, KichThuocTrang));
        if (lan != _lanTai) return; // đã có lần tải mới hơn
        if (ok && trangDto is not null)
        {
            Dong.Clear();
            foreach (var d in trangDto.Items) Dong.Add(new DongDanhGia(d, _tenLoai.GetValueOrDefault(d.RoomTypeId, "")));
            TongSo = trangDto.Total;
            Chon = null;
            if (Dong.Count == 0 && Trang > 1 && TongSo > 0) { Trang = TongTrang; await TaiAsync(false, giuThongBao: true); return; } // vừa xóa hết dòng của trang cuối
        }
        else if (!ok)
        {
            Dong.Clear(); TongSo = 0; Chon = null;
        }
        OnPropertyChanged(nameof(KhongCoDong));
        OnPropertyChanged(nameof(TomTatTrang));
        CapNhatNut();
        await TaiThongKeAsync();
    }

    private async Task TaiThongKeAsync()
    {
        try
        {
            var ds = await _api.GetThongKeDanhGiaAsync();
            ThongKe.Clear();
            foreach (var x in ds)
                ThongKe.Add(new DongThongKeDanhGia(string.IsNullOrEmpty(x.TenLoai) ? x.RoomTypeId : $"{x.RoomTypeId} · {x.TenLoai}", x.TotalReviews == 0 ? "—" : x.AverageRating.ToString("0.0"), x.TotalReviews.ToString()));
            ThongBaoThongKe = ds.Count == 0 ? "Chưa có đánh giá nào đang hiển thị." : "";
        }
        catch (LoiYeuCauApi ex) when (ex.StatusCode == System.Net.HttpStatusCode.Forbidden) { ThongKe.Clear(); ThongBaoThongKe = "Bạn không có quyền xem thống kê điểm trung bình."; }
        catch (LoiYeuCauApi ex) { ThongKe.Clear(); ThongBaoThongKe = ApiClient.LaMongoTat(ex) ? "Không có thống kê vì MongoDB đang tắt." : ex.Message; }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException) { ThongKe.Clear(); ThongBaoThongKe = "Không tải được thống kê."; }
    }

    [RelayCommand] private Task LocAsync() => TaiAsync(true);
    [RelayCommand] private Task LamMoiAsync() => TaiAsync(false);
    [RelayCommand] private Task TrangTruocAsync() { if (CoTheTrangTruoc) { Trang--; return TaiAsync(false); } return Task.CompletedTask; }
    [RelayCommand] private Task TrangSauAsync() { if (CoTheTrangSau) { Trang++; return TaiAsync(false); } return Task.CompletedTask; }

    [RelayCommand]
    private void An()
    {
        if (!CoTheAn) return;
        LyDoAn = "";
        DangNhapLyDo = true;
        Bao("");
    }

    [RelayCommand] private void HuyAn() { DangNhapLyDo = false; LyDoAn = ""; }

    [RelayCommand]
    private async Task XacNhanAnAsync()
    {
        if (Chon is null) return;
        if (string.IsNullOrWhiteSpace(LyDoAn)) { Bao("Cần nhập lý do khi ẩn đánh giá.", true); return; }
        var id = Chon.Id;
        var lyDo = LyDoAn.Trim();
        if (await ChayAsync(() => _api.DatTrangThaiDanhGiaAsync(id, false, lyDo)))
        {
            Bao("Đã ẩn đánh giá — khách không còn thấy trên trang web.");
            await TaiAsync(false, giuThongBao: true);
        }
    }

    [RelayCommand]
    private async Task HienLaiAsync()
    {
        if (!CoTheHien || Chon is null) return;
        var id = Chon.Id;
        if (await ChayAsync(() => _api.DatTrangThaiDanhGiaAsync(id, true, null)))
        {
            Bao("Đã hiện lại đánh giá trên trang web.");
            await TaiAsync(false, giuThongBao: true);
        }
    }

    [RelayCommand]
    private async Task XoaAsync()
    {
        if (!CoTheXoa || Chon is null) return;
        var d = Chon;
        var noiDung = $"Xóa vĩnh viễn đánh giá {d.Sao} của \"{d.Khach}\"?" + (d.Dto.IsSeed ? "\nĐây là dữ liệu mẫu." : "") + "\nKhông thể hoàn tác (muốn chỉ giấu khỏi khách hãy dùng \"Ẩn\").";
        if (!HopThoai.XacNhan("Xóa đánh giá", noiDung)) return;
        if (await ChayAsync(() => _api.XoaDanhGiaAsync(d.Id)))
        {
            Bao("Đã xóa đánh giá.");
            await TaiAsync(false, giuThongBao: true);
        }
    }
}
