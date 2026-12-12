using System.Collections.ObjectModel;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using HotelNoSQL.Desktop.Services;

namespace HotelNoSQL.Desktop.ViewModels;

/// <summary>Nền chung cho một tab của màn D26: thông báo (NoticeBar), cờ đang tải, xử lý lỗi API/MongoDB tắt thống nhất.</summary>
public abstract partial class TabMongoViewModel : ObservableObject
{
    public abstract string TieuDe { get; }
    public abstract string MaTuDong { get; }

    [ObservableProperty] private string thongBao = "";
    [ObservableProperty] private bool thongBaoLaLoi;
    private bool _dangTai;
    public bool DangTai
    {
        get => _dangTai;
        protected set { if (SetProperty(ref _dangTai, value)) KhiDangTaiDoi(); }
    }

    /// <summary>Lớp con ghi đè để cập nhật các thuộc tính phụ thuộc cờ đang tải (nút bật/tắt...).</summary>
    protected virtual void KhiDangTaiDoi() { }

    protected void Bao(string noiDung, bool loi = false) { ThongBao = noiDung; ThongBaoLaLoi = loi; }

    protected void BaoLoi(Exception ex)
    {
        switch (ex)
        {
            case LoiYeuCauApi a when ApiClient.LaMongoTat(a):
                Bao("MongoDB tạm thời không khả dụng. Các màn hình khác vẫn dùng bình thường; hãy thử lại sau.", true); break;
            case LoiYeuCauApi a: Bao(a.Message, true); break;
            case HttpRequestException: Bao("Không kết nối được máy chủ API.", true); break;
            case TaskCanceledException: Bao("Máy chủ phản hồi quá chậm, hãy thử lại.", true); break;
        }
    }

    /// <summary>Chạy một thao tác gọi API; lỗi được hiện trên NoticeBar. Trả true nếu thành công.</summary>
    protected async Task<bool> ChayAsync(Func<Task> viec)
    {
        DangTai = true;
        try { await viec(); return true; }
        catch (Exception ex) when (ex is LoiYeuCauApi or HttpRequestException or TaskCanceledException) { BaoLoi(ex); return false; }
        finally { DangTai = false; }
    }

    protected static DateTime Gio(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    protected static string RutGon(string? s, int toiDa)
    {
        s = (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        return s.Length <= toiDa ? s : s[..(toiDa - 1)] + "…";
    }
}

/// <summary>D26 "Nội dung &amp; đánh giá (MongoDB)": mỗi tab chỉ có khi người dùng đủ quyền của tab đó.</summary>
public sealed partial class NoiDungMongoViewModel : ObservableObject
{
    public ObservableCollection<TabMongoViewModel> CacTab { get; } = [];
    [ObservableProperty] private TabMongoViewModel? tabDangChon;

    public NoiDungMongoViewModel(ApiClient api)
    {
        var s = AppSession.Current;
        if (s.CoQuyen(QuyenHeThong.DuyetNghiepVu)) CacTab.Add(new DuyetDanhGiaViewModel(api));
        if (s.CoQuyen(QuyenHeThong.QuanTriHeThong)) CacTab.Add(new FaqMongoViewModel(api));
        if (s.CoQuyen(QuyenHeThong.QuanLyPhong)) CacTab.Add(new HoSoLoaiPhongViewModel(api));
        if (s.CoQuyen(QuyenHeThong.ThaoTacLeTan) || s.CoQuyen(QuyenHeThong.DuyetNghiepVu)) CacTab.Add(new NhatKyCaViewModel(api));
        TabDangChon = CacTab.FirstOrDefault(); // TabControl gắn ItemsSource không tự chọn tab đầu
    }

    public static bool CoQuyenMoManHinh(AppSession s)
        => s.CoQuyen(QuyenHeThong.DuyetNghiepVu) || s.CoQuyen(QuyenHeThong.QuanTriHeThong) || s.CoQuyen(QuyenHeThong.QuanLyPhong) || s.CoQuyen(QuyenHeThong.ThaoTacLeTan);
}
