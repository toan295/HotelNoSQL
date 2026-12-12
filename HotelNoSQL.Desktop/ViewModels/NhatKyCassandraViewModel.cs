using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HotelNoSQL.Desktop.Services;

namespace HotelNoSQL.Desktop.ViewModels;

public sealed record LuaChonTruyVan(string Ma, string Ten);

/// <summary>Một dòng kết quả chung cho các truy vấn Cassandra (mỗi truy vấn điền các cột theo ý nghĩa riêng).</summary>
public sealed class DongNhatKyNoSql
{
    public string ThoiGian { get; init; } = "";
    public string ChuThe { get; init; } = "";
    public string NoiDung { get; init; } = "";
    public string DoiTuong { get; init; } = "";
    public string KetQua { get; init; } = "";
    public string ChiTiet { get; init; } = "";
}

public sealed record DongMauTimKiem(string Mau, int SoLan);
public sealed record DongTheoGio(string Gio, int SoLuot);

/// <summary>Tab "Nhật ký Cassandra" của màn hình Nhật ký hệ thống: 5 kiểu truy vấn + phân trang pageState + backfill.</summary>
public partial class NhatKyCassandraViewModel : ObservableObject
{
    public const int SoDongMoiLan = 50;
    private const int SoNgayBackfillToiDa = 90;

    // Hành động phổ biến (ô tự do vẫn gõ được tên bất kỳ).
    public static readonly string[] HanhDongPhoBien =
    [
        "DANG_NHAP_THANH_CONG", "DANG_NHAP_THAT_BAI", "TAO_DAT_PHONG", "HUY_DAT_PHONG", "XAC_NHAN_COC", "NHAN_PHONG", "NHAN_PHONG_VANG_LAI",
        "TRA_PHONG", "DOI_TINH_TRANG_PHONG", "TAO_KHACH", "SUA_KHACH", "MO_KHOA_DANG_NHAP_REDIS"
    ];

    private readonly ApiClient _api;
    private int _lanTai;

    public ObservableCollection<LuaChonTruyVan> CacTruyVan { get; } = [];
    public ObservableCollection<DongNhatKyNoSql> Dong { get; } = [];
    public ObservableCollection<DongMauTimKiem> MauTimKiem { get; } = [];
    public ObservableCollection<DongTheoGio> TheoGio { get; } = [];
    public IReadOnlyList<string> DanhSachHanhDong => HanhDongPhoBien;

    public bool CoQuyenQuanTri { get; } = AppSession.Current.CoQuyen(QuyenHeThong.QuanTriHeThong);

    [ObservableProperty] private string loaiTruyVan = "user";
    [ObservableProperty] private string nguoiDung = "";
    [ObservableProperty] private string thang = DateTime.Now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    [ObservableProperty] private string hanhDong = "DANG_NHAP_THANH_CONG";
    [ObservableProperty] private DateTime? ngay = DateTime.Today;
    [ObservableProperty] private string maPhong = "";

    [ObservableProperty] private string? trangTiepTheo;     // pageState của Cassandra
    [ObservableProperty] private bool dangTai;
    [ObservableProperty] private string thongBao = "";
    [ObservableProperty] private bool thongBaoLaLoi;
    [ObservableProperty] private string tomTat = "";
    [ObservableProperty] private bool daTruyVan;

    // Thống kê tìm kiếm
    [ObservableProperty] private string tongLuotTim = "";
    [ObservableProperty] private string khongRaKetQua = "";

    // Backfill (QuanTriHeThong)
    [ObservableProperty] private DateTime? backfillTuNgay = DateTime.Today.AddDays(-6);
    [ObservableProperty] private DateTime? backfillDenNgay = DateTime.Today;
    [ObservableProperty] private string ketQuaBackfill = "";
    [ObservableProperty] private bool dangBackfill;

    public bool CanUser => LoaiTruyVan == "user";
    public bool CanAction => LoaiTruyVan == "action";
    public bool CanRoom => LoaiTruyVan == "room";
    public bool CanStay => LoaiTruyVan == "stay";
    public bool CanSearch => LoaiTruyVan == "search";
    public bool CanThang => CanUser || CanRoom;
    public bool CanNgay => CanAction || CanStay || CanSearch;
    public bool CoTheTaiThem => !string.IsNullOrEmpty(TrangTiepTheo) && !DangTai;
    public bool HienBangDong => !CanSearch;

    public NhatKyCassandraViewModel(ApiClient api)
    {
        _api = api;
        var s = AppSession.Current;
        CacTruyVan.Add(new("user", "Theo người dùng (user + tháng)"));
        CacTruyVan.Add(new("action", "Theo hành động (hành động + ngày)"));
        CacTruyVan.Add(new("room", "Lịch sử tình trạng phòng (mã phòng + tháng)"));
        if (s.CoQuyen(QuyenHeThong.XemLuuTru)) CacTruyVan.Add(new("stay", "Nhật ký lưu trú (ngày)"));
        if (s.CoQuyen(QuyenHeThong.XemBaoCao)) CacTruyVan.Add(new("search", "Thống kê tìm kiếm (ngày)"));
    }

    partial void OnLoaiTruyVanChanged(string value)
    {
        foreach (var n in new[] { nameof(CanUser), nameof(CanAction), nameof(CanRoom), nameof(CanStay), nameof(CanSearch), nameof(CanThang), nameof(CanNgay), nameof(HienBangDong) })
            OnPropertyChanged(n);
        XoaKetQua();
    }

    partial void OnTrangTiepTheoChanged(string? value) => OnPropertyChanged(nameof(CoTheTaiThem));
    partial void OnDangTaiChanged(bool value) => OnPropertyChanged(nameof(CoTheTaiThem));

    private void XoaKetQua()
    {
        Dong.Clear(); MauTimKiem.Clear(); TheoGio.Clear();
        TrangTiepTheo = null; TomTat = ""; DaTruyVan = false; TongLuotTim = ""; KhongRaKetQua = "";
        DatThongBao("", false);
    }

    private void DatThongBao(string nd, bool loi) { ThongBao = nd; ThongBaoLaLoi = loi; }

    private static bool ThangHopLe(string t) => DateTime.TryParseExact(t?.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    [RelayCommand]
    private Task TruyVanAsync() => TaiAsync(taiThem: false);

    [RelayCommand]
    private Task TaiThemAsync() => TaiAsync(taiThem: true);

    private string? KiemTraDauVao() => LoaiTruyVan switch
    {
        "user" when string.IsNullOrWhiteSpace(NguoiDung) => "Nhập tên đăng nhập cần xem.",
        "user" when !ThangHopLe(Thang) => "Tháng phải có dạng yyyy-MM (ví dụ 2026-11).",
        "action" when string.IsNullOrWhiteSpace(HanhDong) => "Chọn hoặc nhập tên hành động.",
        "action" or "stay" or "search" when Ngay is null => "Chọn ngày cần xem.",
        "room" when string.IsNullOrWhiteSpace(MaPhong) => "Nhập mã phòng (ví dụ P101).",
        "room" when !ThangHopLe(Thang) => "Tháng phải có dạng yyyy-MM (ví dụ 2026-11).",
        _ => null
    };

    private async Task TaiAsync(bool taiThem)
    {
        if (DangTai) return;
        if (!taiThem && KiemTraDauVao() is { } loiDauVao) { DatThongBao(loiDauVao, true); return; }
        if (taiThem && string.IsNullOrEmpty(TrangTiepTheo)) return;

        var lan = ++_lanTai;
        DangTai = true;
        if (!taiThem) { Dong.Clear(); MauTimKiem.Clear(); TheoGio.Clear(); TrangTiepTheo = null; }
        DatThongBao("", false);
        try
        {
            switch (LoaiTruyVan)
            {
                case "user":
                {
                    var kq = await _api.GetNhatKyTheoNguoiDungAsync(NguoiDung.Trim(), Thang.Trim(), SoDongMoiLan, taiThem ? TrangTiepTheo : null);
                    if (lan != _lanTai) return;
                    foreach (var a in kq.Items) Dong.Add(TuAudit(a, hienNguoi: false));
                    TrangTiepTheo = kq.NextPageState;
                    break;
                }
                case "action":
                {
                    var kq = await _api.GetNhatKyTheoHanhDongAsync(HanhDong.Trim(), Ngay!.Value, SoDongMoiLan, taiThem ? TrangTiepTheo : null);
                    if (lan != _lanTai) return;
                    foreach (var a in kq.Items) Dong.Add(TuAudit(a, hienNguoi: true));
                    TrangTiepTheo = kq.NextPageState;
                    break;
                }
                case "room":
                {
                    var ds = await _api.GetLichSuTinhTrangPhongNoSqlAsync(MaPhong.Trim(), Thang.Trim());
                    if (lan != _lanTai) return;
                    foreach (var r in ds)
                        Dong.Add(new DongNhatKyNoSql { ThoiGian = Gio(r.ChangedAt), ChuThe = r.ChangedBy ?? "—", NoiDung = $"{r.OldStatus} → {r.NewStatus}", DoiTuong = r.RoomId, KetQua = "", ChiTiet = r.Note ?? "" });
                    break;
                }
                case "stay":
                {
                    var ds = await _api.GetNhatKyLuuTruNoSqlAsync(Ngay!.Value);
                    if (lan != _lanTai) return;
                    foreach (var l in ds)
                        Dong.Add(new DongNhatKyNoSql
                        {
                            ThoiGian = Gio(l.CheckinTime), ChuThe = l.FullName, NoiDung = $"Phòng {l.RoomNo}", DoiTuong = l.BookingRoomId,
                            KetQua = string.IsNullOrEmpty(l.IdType) ? "" : $"{l.IdType}: {l.IdNumber ?? "—"}",
                            ChiTiet = l.ExpectedCheckout is { } d ? $"Trả dự kiến {d:dd/MM/yyyy}" : ""
                        });
                    break;
                }
                case "search":
                {
                    var t = await _api.GetThongKeTimKiemAsync(Ngay!.Value);
                    if (lan != _lanTai) return;
                    TongLuotTim = t.TotalSearches.ToString();
                    KhongRaKetQua = t.NoResultSearches.ToString();
                    foreach (var m in t.TopPatterns)
                        MauTimKiem.Add(new DongMauTimKiem($"{(m.Checkin is { } a ? a.ToString("dd/MM") : "—")} → {(m.Checkout is { } b ? b.ToString("dd/MM") : "—")} · {(m.Guests is { } g ? g + " khách" : "—")}", m.Count));
                    foreach (var kv in t.ByHour.Where(x => x.Value > 0).OrderBy(x => int.Parse(x.Key, CultureInfo.InvariantCulture)))
                        TheoGio.Add(new DongTheoGio($"{int.Parse(kv.Key, CultureInfo.InvariantCulture):00}:00", kv.Value));
                    break;
                }
            }
            DaTruyVan = true;
            TomTat = LoaiTruyVan == "search"
                ? "Thống kê gom phía ứng dụng từ một partition theo ngày (Cassandra không có GROUP BY phức tạp)."
                : Dong.Count == 0 ? "Không có dòng nào." : $"Đã tải {Dong.Count} dòng" + (string.IsNullOrEmpty(TrangTiepTheo) ? " (hết dữ liệu)." : " — bấm \"Tải thêm\" để xem tiếp.");
        }
        catch (LoiYeuCauApi ex) when (LaCassandraTat(ex)) { DatThongBao("Cassandra tạm thời không khả dụng. Nhật ký SQL ở tab bên cạnh vẫn dùng được.", true); }
        catch (LoiYeuCauApi ex) { DatThongBao(ex.Message, true); }
        catch (HttpRequestException) { DatThongBao("Không kết nối được máy chủ API.", true); }
        finally { if (lan == _lanTai) DangTai = false; }
    }

    private static bool LaCassandraTat(LoiYeuCauApi ex) => ex.MaLoi == "CASSANDRA_KHONG_KHA_DUNG" || ex.StatusCode == HttpStatusCode.ServiceUnavailable;

    private static string Gio(DateTimeOffset t) => t.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");

    private static DongNhatKyNoSql TuAudit(AuditNoSqlDto a, bool hienNguoi) => new()
    {
        ThoiGian = Gio(a.EventTime),
        ChuThe = a.UserId,
        NoiDung = a.ActionType,
        DoiTuong = string.IsNullOrEmpty(a.EntityId) ? a.EntityType ?? "" : $"{a.EntityType}:{a.EntityId}",
        KetQua = a.Result switch { "THANH_CONG" => "Thành công", "THAT_BAI" => "Thất bại", "TU_CHOI" => "Bị từ chối", var r => r },
        ChiTiet = string.Join(" · ", new[] { a.ErrorCode, a.Detail, a.Ip is { Length: > 0 } ip ? "IP " + ip : null }.Where(x => !string.IsNullOrEmpty(x)))
    };

    [RelayCommand]
    private async Task DongBoLaiAsync()
    {
        if (!CoQuyenQuanTri || DangBackfill) return;
        if (BackfillTuNgay is not { } tu || BackfillDenNgay is not { } den) { KetQuaBackfill = "Chọn đủ khoảng ngày."; DatThongBao("Chọn đủ khoảng ngày cần đồng bộ.", true); return; }
        if (den < tu) { DatThongBao("Từ ngày phải trước hoặc bằng đến ngày.", true); return; }
        if ((den.Date - tu.Date).Days + 1 > SoNgayBackfillToiDa) { DatThongBao($"Mỗi lần đồng bộ tối đa {SoNgayBackfillToiDa} ngày.", true); return; }
        if (!HopThoai.XacNhan("Đồng bộ lại từ SQL", $"Đẩy nhật ký thao tác và lịch sử tình trạng phòng từ {tu:dd/MM/yyyy} đến {den:dd/MM/yyyy} từ SQL Server sang Cassandra. Chạy lại nhiều lần không bị trùng dòng. Tiếp tục?")) return;

        DangBackfill = true;
        KetQuaBackfill = "Đang đồng bộ…";
        DatThongBao("", false);
        try
        {
            var kq = await _api.DongBoLaiNhatKyAsync(tu, den);
            KetQuaBackfill = $"Đã đẩy {kq.AuditRows} dòng nhật ký thao tác và {kq.RoomStatusRows} dòng tình trạng phòng.";
        }
        catch (LoiYeuCauApi ex) when (LaCassandraTat(ex)) { KetQuaBackfill = ""; DatThongBao("Cassandra tạm thời không khả dụng, chưa đồng bộ được.", true); }
        catch (LoiYeuCauApi ex) { KetQuaBackfill = ""; DatThongBao(ex.Message, true); }
        catch (HttpRequestException) { KetQuaBackfill = ""; DatThongBao("Không kết nối được máy chủ API.", true); }
        finally { DangBackfill = false; }
    }
}
