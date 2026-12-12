using System.Collections.ObjectModel;
using System.Net.Http;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HotelNoSQL.Desktop.Services;

namespace HotelNoSQL.Desktop.ViewModels;

/// <summary>Thẻ trạng thái một CSDL NoSQL (chữ + màu, không chỉ dựa vào màu).</summary>
public partial class TheNoSqlViewModel : ObservableObject
{
    [ObservableProperty] private string ten = "";
    [ObservableProperty] private string trangThai = "";      // up | down | disabled | unknown
    [ObservableProperty] private string doTre = "—";
    [ObservableProperty] private string chiTiet = "";

    public string NhanTrangThai => TrangThai switch
    {
        "up" => "Hoạt động",
        "down" => "Ngừng",
        "disabled" => "Tắt cấu hình",
        _ => "Chưa rõ"
    };

    partial void OnTrangThaiChanged(string value) => OnPropertyChanged(nameof(NhanTrangThai));
}

/// <summary>Một dòng "phiếu đang giữ phòng": đếm ngược mượt phía client giữa các lần làm mới.</summary>
public partial class PhieuGiuPhongViewModel : ObservableObject
{
    public string MaPhieuDat { get; }
    public string Khach { get; }
    public DateTimeOffset HetHan { get; }
    private readonly DateTimeOffset _mocTai;
    private readonly long _giayConLaiLucTai;

    public PhieuGiuPhongViewModel(RedisGiuPhongDto dto)
    {
        MaPhieuDat = dto.MaPhieuDat;
        Khach = string.IsNullOrEmpty(dto.MaKhach) ? "—" : dto.MaKhach!;
        HetHan = dto.ExpiresAt;
        _mocTai = DateTimeOffset.UtcNow;
        _giayConLaiLucTai = dto.SecondsLeft;
    }

    public string HetHanLuc => HetHan.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");
    public long ConLaiGiay => Math.Max(0, _giayConLaiLucTai - (long)(DateTimeOffset.UtcNow - _mocTai).TotalSeconds);
    public bool DaHet => ConLaiGiay <= 0;
    public string ConLai => DaHet ? "Hết hạn – chờ hệ thống dọn" : $"{ConLaiGiay / 60:00}:{ConLaiGiay % 60:00}";

    public void CapNhatDemNguoc()
    {
        OnPropertyChanged(nameof(ConLaiGiay));
        OnPropertyChanged(nameof(ConLai));
        OnPropertyChanged(nameof(DaHet));
    }
}

public sealed class KhoaDangNhapViewModel
{
    public string User { get; init; } = "";
    public long Fails { get; init; }
    public string ConLai { get; init; } = "";
    public bool Locked { get; init; }
    public string TrangThai => Locked ? "Đang bị khóa" : "Đang đếm lần sai";
}

public partial class GiamSatNoSqlViewModel : ObservableObject, IDisposable
{
    private readonly ApiClient _api;
    private readonly DispatcherTimer _timerLamMoi = new() { Interval = TimeSpan.FromSeconds(10) };
    private readonly DispatcherTimer _timerDemNguoc = new() { Interval = TimeSpan.FromSeconds(1) };
    private CancellationTokenSource? _huy = new();
    private bool _dangLamMoi;

    public ObservableCollection<TheNoSqlViewModel> CacThe { get; } = [];
    public ObservableCollection<PhieuGiuPhongViewModel> PhieuDangGiu { get; } = [];
    public ObservableCollection<KhoaDangNhapViewModel> TaiKhoanBiKhoa { get; } = [];

    public bool CoQuyenQuanTri { get; } = AppSession.Current.CoQuyen(QuyenHeThong.QuanTriHeThong);

    // Khu 1: sức khỏe 4 CSDL
    [ObservableProperty] private string thongBaoThe = "";
    [ObservableProperty] private bool loiThe;
    [ObservableProperty] private string lanLamMoiCuoi = "Chưa tải";
    [ObservableProperty] private bool dangTai;

    // Khu 2: Elasticsearch
    [ObservableProperty] private string esTrangThai = "—";
    [ObservableProperty] private string esOutboxChoXuLy = "—";
    [ObservableProperty] private string esOutboxLoi = "—";
    [ObservableProperty] private string esXuLyCuoi = "—";
    [ObservableProperty] private string esSoKhach = "—";
    [ObservableProperty] private string esSoLoaiPhong = "—";
    [ObservableProperty] private string thongBaoEs = "";
    [ObservableProperty] private bool loiEs;
    [ObservableProperty] private bool dangDanhChiMuc;

    // Khu 3 + 4: Redis
    [ObservableProperty] private string redisTrangThai = "—";
    [ObservableProperty] private string redisSoKhoaTonPhong = "—";
    [ObservableProperty] private string thongBaoGiuPhong = "";
    [ObservableProperty] private bool loiGiuPhong;
    [ObservableProperty] private string thongBaoKhoa = "";
    [ObservableProperty] private bool loiKhoa;

    public bool KhongCoPhieuGiu => PhieuDangGiu.Count == 0;
    public bool KhongCoKhoa => TaiKhoanBiKhoa.Count == 0;

    public GiamSatNoSqlViewModel(ApiClient api)
    {
        _api = api;
        foreach (var ten in new[] { "MongoDB", "Redis", "Cassandra", "Elasticsearch" })
            CacThe.Add(new TheNoSqlViewModel { Ten = ten, TrangThai = "unknown", ChiTiet = "Đang kiểm tra…" });

        _timerLamMoi.Tick += async (_, _) => await LamMoiAsync();
        _timerDemNguoc.Tick += (_, _) => { foreach (var p in PhieuDangGiu) p.CapNhatDemNguoc(); };
        _timerLamMoi.Start();
        _timerDemNguoc.Start();
        _ = LamMoiAsync();
    }

    public void Dispose()
    {
        _timerLamMoi.Stop();
        _timerDemNguoc.Stop();
        _huy?.Cancel();
        _huy?.Dispose();
        _huy = null;
    }

    private static string TenThe(string name) => name.ToLowerInvariant() switch
    {
        "mongo" => "MongoDB",
        "elasticsearch" => "Elasticsearch",
        var n => char.ToUpperInvariant(n[0]) + n[1..]
    };

    [RelayCommand]
    public async Task LamMoiAsync()
    {
        if (_dangLamMoi) return;
        _dangLamMoi = true;
        DangTai = true;
        try
        {
            // Mỗi khu tự xử lý lỗi riêng: một API lỗi không làm trắng cả màn hình.
            await Task.WhenAll(TaiTheAsync(), TaiElasticAsync(), TaiRedisAsync());
            LanLamMoiCuoi = "Cập nhật lúc " + DateTime.Now.ToString("HH:mm:ss");
        }
        finally
        {
            _dangLamMoi = false;
            DangTai = false;
        }
    }

    private async Task TaiTheAsync()
    {
        try
        {
            var ds = await _api.GetNoSqlHealthAsync(_huy?.Token ?? default);
            foreach (var h in ds)
            {
                var the = CacThe.FirstOrDefault(x => x.Ten == TenThe(h.Name));
                if (the is null) continue;
                the.TrangThai = h.Status;
                the.DoTre = h.Status == "disabled" ? "—" : $"{h.LatencyMs} ms";
                the.ChiTiet = h.Detail ?? "";
            }
            ThongBaoThe = ""; LoiThe = false;
        }
        catch (OperationCanceledException) { }
        catch (LoiYeuCauApi ex) { DatThongBaoThe(ex.Message); }
        catch (HttpRequestException) { DatThongBaoThe("Không kết nối được máy chủ API."); }
    }

    private void DatThongBaoThe(string noiDung)
    {
        ThongBaoThe = noiDung; LoiThe = true;
        foreach (var the in CacThe) { the.TrangThai = "unknown"; the.DoTre = "—"; the.ChiTiet = "Không đọc được trạng thái."; }
    }

    private async Task TaiElasticAsync()
    {
        try
        {
            var s = await _api.GetSearchStatusAsync();
            EsTrangThai = s.EngineUp ? "Đang hoạt động" : "Ngừng (tìm kiếm dùng SQL dự phòng)";
            EsOutboxChoXuLy = s.OutboxPending.ToString();
            EsOutboxLoi = s.OutboxFailed.ToString();
            EsXuLyCuoi = s.LastProcessedAt is { } t ? t.ToString("dd/MM/yyyy HH:mm:ss") : "Chưa có";
            EsSoKhach = s.IndexCounts.TryGetValue("guests", out var g) && g is not null ? g.ToString()! : "—";
            EsSoLoaiPhong = s.IndexCounts.TryGetValue("roomtypes", out var r) && r is not null ? r.ToString()! : "—";
            if (!LoiEs || ThongBaoEs.StartsWith("Không tải")) { ThongBaoEs = ""; LoiEs = false; }
        }
        catch (LoiYeuCauApi ex) { DatThongBaoEs("Không tải được trạng thái chỉ mục: " + ex.Message, true); }
        catch (HttpRequestException) { DatThongBaoEs("Không tải được trạng thái chỉ mục: không kết nối được máy chủ API.", true); }
    }

    private void DatThongBaoEs(string noiDung, bool loi) { ThongBaoEs = noiDung; LoiEs = loi; }

    [RelayCommand]
    private async Task DanhChiMucLaiAsync()
    {
        if (!CoQuyenQuanTri || DangDanhChiMuc) return;
        if (!HopThoai.XacNhan("Đánh chỉ mục lại", "Đọc toàn bộ khách và loại phòng từ SQL Server rồi đánh chỉ mục lại vào Elasticsearch. Thao tác an toàn nhưng có thể mất vài giây. Tiếp tục?")) return;
        DangDanhChiMuc = true;
        DatThongBaoEs("Đang đánh chỉ mục lại…", false);
        try
        {
            var kq = await _api.DanhChiMucLaiAsync();
            DatThongBaoEs($"Đã đánh chỉ mục {kq.Guests} khách và {kq.RoomTypes} loại phòng trong {kq.TookMs} ms.", false);
        }
        catch (LoiYeuCauApi ex) { DatThongBaoEs(ex.Message, true); }
        catch (HttpRequestException) { DatThongBaoEs("Không kết nối được máy chủ API.", true); }
        finally { DangDanhChiMuc = false; }
        await TaiElasticAsync_GiuThongBao();
    }

    // Sau khi đánh chỉ mục lại: cập nhật số liệu nhưng giữ dòng kết quả vừa hiện.
    private async Task TaiElasticAsync_GiuThongBao()
    {
        var (nd, loi) = (ThongBaoEs, LoiEs);
        await TaiElasticAsync();
        if (!string.IsNullOrEmpty(nd) && !LoiEs) { ThongBaoEs = nd; LoiEs = loi; }
    }

    private async Task TaiRedisAsync()
    {
        try
        {
            var o = await _api.GetRedisTongQuanAsync();
            RedisTrangThai = o.Up ? "Đang hoạt động" : "Ngừng";
            RedisSoKhoaTonPhong = o.Up ? o.AvailabilityKeys.ToString() : "—";

            PhieuDangGiu.Clear();
            foreach (var h in o.Holds) PhieuDangGiu.Add(new PhieuGiuPhongViewModel(h));
            TaiKhoanBiKhoa.Clear();
            foreach (var l in o.LoginLocks)
                TaiKhoanBiKhoa.Add(new KhoaDangNhapViewModel { User = l.User, Fails = l.Fails, Locked = l.Locked, ConLai = l.SecondsLeft >= 60 ? $"{(l.SecondsLeft + 59) / 60} phút" : $"{l.SecondsLeft} giây" });
            OnPropertyChanged(nameof(KhongCoPhieuGiu));
            OnPropertyChanged(nameof(KhongCoKhoa));

            var thongBao = o.Up ? "" : "Redis đang ngừng — hệ thống vẫn chạy bình thường, chỉ chưa có thông tin giữ phòng và khóa đăng nhập tạm.";
            ThongBaoGiuPhong = thongBao; LoiGiuPhong = !o.Up;
            if (!LoiKhoa || ThongBaoKhoa.StartsWith("Không tải") || ThongBaoKhoa.StartsWith("Redis")) { ThongBaoKhoa = thongBao; LoiKhoa = !o.Up; }
        }
        catch (LoiYeuCauApi ex) { DatLoiRedis("Không tải được dữ liệu Redis: " + ex.Message); }
        catch (HttpRequestException) { DatLoiRedis("Không tải được dữ liệu Redis: không kết nối được máy chủ API."); }
    }

    private void DatLoiRedis(string nd)
    {
        ThongBaoGiuPhong = nd; LoiGiuPhong = true;
        ThongBaoKhoa = nd; LoiKhoa = true;
    }

    [RelayCommand]
    private async Task MoKhoaAsync(KhoaDangNhapViewModel? khoa)
    {
        if (khoa is null || !CoQuyenQuanTri) return;
        if (!HopThoai.XacNhan("Mở khóa đăng nhập", $"Xóa bộ đếm đăng nhập sai của \"{khoa.User}\" để tài khoản này đăng nhập lại ngay?")) return;
        try
        {
            await _api.MoKhoaDangNhapRedisAsync(khoa.User);
            ThongBaoKhoa = $"Đã mở khóa đăng nhập tạm cho \"{khoa.User}\"."; LoiKhoa = false;
            await TaiRedisAsync_GiuKhoa();
        }
        catch (LoiYeuCauApi ex) { ThongBaoKhoa = ex.Message; LoiKhoa = true; }
        catch (HttpRequestException) { ThongBaoKhoa = "Không kết nối được máy chủ API."; LoiKhoa = true; }
    }

    private async Task TaiRedisAsync_GiuKhoa()
    {
        var (nd, loi) = (ThongBaoKhoa, LoiKhoa);
        await TaiRedisAsync();
        if (!LoiKhoa) { ThongBaoKhoa = nd; LoiKhoa = loi; }
    }
}
