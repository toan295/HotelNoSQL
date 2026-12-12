using System.Diagnostics;
using System.Text;
using HotelNoSQL.Web.Helpers;
using HotelNoSQL.Web.Models;
using HotelNoSQL.Web.Models.Common;
using HotelNoSQL.Web.Models.Home;
using HotelNoSQL.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Web.Controllers;

public class HomeController : Controller
{
    // Giới hạn chờ cho dữ liệu PHỤ (Mongo/Elasticsearch): quá hạn thì bỏ qua để trang chính không bị chậm.
    private static readonly TimeSpan GioiHanPhu = TimeSpan.FromSeconds(3);

    private readonly ApiClient _apiClient;
    private readonly ILogger<HomeController> _logger;
    private readonly IWebHostEnvironment _env;

    public HomeController(ApiClient apiClient, ILogger<HomeController> logger, IWebHostEnvironment env)
    {
        _apiClient = apiClient;
        _logger = logger;
        _env = env;
    }

    /// <summary>Chờ tối đa <paramref name="han"/>; quá hạn hoặc lỗi → trả null (không ném).</summary>
    private static async Task<T?> VoiGioiHan<T>(Task<T> viec, TimeSpan han) where T : class
    {
        try
        {
            return await Task.WhenAny(viec, Task.Delay(han)) == viec ? await viec : null;
        }
        catch (Exception ex) when (ex is not ApiSessionExpiredException)
        {
            return null;
        }
    }

    /// <summary>Điểm TB + số đánh giá cho từng loại phòng (gọi song song, lỗi thì bỏ qua) để gắn lên thẻ loại phòng.</summary>
    private async Task<Dictionary<string, ReviewStatsViewModel>> LayDiemAsync(IEnumerable<string> maLoais)
    {
        var tasks = maLoais.Where(MaThamChieu.HopLe).Distinct()
            .Select(async ma => (Ma: ma, Kq: await VoiGioiHan(_apiClient.GetAsync<ReviewStatsViewModel>($"api/v1/room-types/{Uri.EscapeDataString(ma)}/reviews/stats"), TimeSpan.FromSeconds(2))))
            .ToList();
        var kq = await Task.WhenAll(tasks);
        return kq.Where(x => x.Kq is { Success: true, Data.TotalReviews: > 0 }).ToDictionary(x => x.Ma, x => x.Kq!.Data!);
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var result = await _apiClient.GetAsync<List<RoomTypeViewModel>>("api/v1/room-types");

        if (!result.Success)
            _logger.LogWarning("Không lấy được danh sách loại phòng từ API: {Message}", result.ErrorMessage);

        var ds = result.Data ?? new List<RoomTypeViewModel>();
        ViewBag.Diem = await LayDiemAsync(ds.Select(x => x.MaLoai));
        return View(ds);
    }

    [HttpGet]
    public async Task<IActionResult> About()
    {
        var result = await _apiClient.GetAsync<List<RoomTypeViewModel>>("api/v1/room-types");
        return View(result.Data ?? new List<RoomTypeViewModel>());
    }

    [HttpGet]
    public async Task<IActionResult> Search(DateOnly? ngayNhan, DateOnly? ngayTra, int soKhach = 1,
        string? q = null, long? minPrice = null, long? maxPrice = null, [FromQuery] string[]? amenity = null, string? debug = null)
    {
        soKhach = Math.Max(soKhach, 1);
        var model = new SearchViewModel { NgayNhan = ngayNhan, NgayTra = ngayTra, SoKhach = soKhach };
        var daGuiForm = Request.Query.ContainsKey("ngayNhan") || Request.Query.ContainsKey("ngayTra") || Request.Query.ContainsKey("soKhach");
        model.ThieuNgay = daGuiForm && (ngayNhan is null || ngayTra is null);

        // ----- Bộ lọc từ khóa / giá / tiện nghi (Elasticsearch, có fallback SQL ở phía API) -----
        model.Q = string.IsNullOrWhiteSpace(q) ? null : (q.Trim().Length > 100 ? q.Trim()[..100] : q.Trim());
        model.MinPrice = minPrice is > 0 ? minPrice : null;
        model.MaxPrice = maxPrice is > 0 ? maxPrice : null;
        model.Amenities = (amenity ?? []).Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim()).Distinct().Take(10).ToList();
        model.HienNhanEngine = _env.IsDevelopment() || debug == "1";
        model.DaLocTheoTuKhoa = model.Q is not null || model.MinPrice is not null || model.MaxPrice is not null || model.Amenities.Count > 0;

        SearchPageResultViewModel<RoomTypeHitViewModel>? ketQuaTuKhoa = null;
        if (model.DaLocTheoTuKhoa)
        {
            var qs = new StringBuilder("api/v1/search/room-types?pageSize=50");
            if (model.Q is not null) qs.Append("&q=").Append(Uri.EscapeDataString(model.Q));
            if (model.MinPrice is { } lo) qs.Append("&minPrice=").Append(lo);
            if (model.MaxPrice is { } hi) qs.Append("&maxPrice=").Append(hi);
            foreach (var a in model.Amenities) qs.Append("&amenity=").Append(Uri.EscapeDataString(a));
            if (soKhach > 1) qs.Append("&guests=").Append(soKhach);

            var r = await _apiClient.GetAsync<SearchPageResultViewModel<RoomTypeHitViewModel>>(qs.ToString());
            if (r.Success && r.Data is not null)
            {
                ketQuaTuKhoa = r.Data;
                model.Engine = r.Data.Engine;
            }
            else
            {
                _logger.LogWarning("Tìm loại phòng theo từ khóa lỗi: {Message}", r.ErrorMessage);
                model.ThongBaoLoi = "Tạm thời chưa tìm kiếm theo từ khóa được. Vui lòng thử lại sau.";
            }
        }

        if (ngayNhan is { } checkin && ngayTra is { } checkout && checkout > checkin)
        {
            model.DaLocTheoNgay = true;
            var result = await _apiClient.GetAsync<List<RoomTypeAvailabilityViewModel>>(
                $"api/v1/room-types/availability?checkin={checkin:yyyy-MM-dd}&checkout={checkout:yyyy-MM-dd}&guests={soKhach}");

            if (!result.Success)
            {
                _logger.LogWarning("Không lấy được tồn phòng từ API: {Message}", result.ErrorMessage);
                model.ThongBaoLoi = result.ErrorMessage;
            }

            var ds = result.Data ?? new List<RoomTypeAvailabilityViewModel>();
            // Có cả ngày lẫn từ khóa/bộ lọc: giữ kết quả tồn phòng như cũ, chỉ lọc theo tập loại phòng khớp từ khóa.
            if (ketQuaTuKhoa is not null)
            {
                var khop = ketQuaTuKhoa.Items.Select(x => x.MaLoai).ToHashSet(StringComparer.OrdinalIgnoreCase);
                ds = ds.Where(x => khop.Contains(x.MaLoai)).ToList();
            }
            model.DanhSachLoaiPhong = ds;
        }
        else if (ketQuaTuKhoa is not null)
        {
            model.DanhSachLoaiPhong = ketQuaTuKhoa.Items.Select(x => new RoomTypeAvailabilityViewModel
            {
                MaLoai = x.MaLoai, TenLoai = x.Ten, SoNguoiTieuChuan = x.SucChua, SucChuaToiDa = x.SucChua,
                DonGia = x.Gia, PhuThu = 0, SoPhongTrong = -1
            }).ToList();
        }
        else if (!model.DaLocTheoTuKhoa || model.ThongBaoLoi is null)
        {
            var result = await _apiClient.GetAsync<List<RoomTypeViewModel>>("api/v1/room-types");

            if (!result.Success)
                _logger.LogWarning("Không lấy được danh sách loại phòng từ API: {Message}", result.ErrorMessage);

            model.DanhSachLoaiPhong = (result.Data ?? new List<RoomTypeViewModel>())
                .Select(x => new RoomTypeAvailabilityViewModel
                {
                    MaLoai = x.MaLoai,
                    TenLoai = x.TenLoai,
                    SoNguoiTieuChuan = x.SoNguoiTieuChuan,
                    DonGia = x.DonGia,
                    PhuThu = x.PhuThu,
                    SoPhongTrong = -1
                })
                .ToList();
        }

        ViewBag.Diem = await LayDiemAsync(model.DanhSachLoaiPhong.Select(x => x.MaLoai));
        return View(model);
    }

    /// <summary>Gợi ý khi gõ (JSON nhỏ cho JS). Mọi lỗi → mảng rỗng, không bao giờ 500.</summary>
    [HttpGet]
    public async Task<IActionResult> Suggest(string? q)
    {
        q = q?.Trim();
        if (string.IsNullOrEmpty(q)) return Json(Array.Empty<object>());
        if (q.Length > 50) q = q[..50];

        var r = await VoiGioiHan(_apiClient.GetAsync<SuggestResultViewModel>($"api/v1/search/suggest?type=roomtypes&size=8&q={Uri.EscapeDataString(q)}"), TimeSpan.FromSeconds(3));
        if (r is not { Success: true, Data: not null }) return Json(Array.Empty<object>());
        return Json(r.Data.Items.Take(8).Select(x => new { maLoai = x.Id, ten = x.Label }));
    }

    [HttpGet]
    public async Task<IActionResult> Detail(string maLoai, int trang = 1, int? sao = null, string? sapXep = null)
    {
        var maUrl = MaThamChieu.DoanDuongDan(maLoai);
        if (maUrl is null)
            return NotFound();

        var result = await _apiClient.GetAsync<RoomTypeViewModel>($"api/v1/room-types/{maUrl}");

        if (!result.Success || result.Data is null)
            return result.KhongKetNoi ? StatusCode(503) : NotFound();

        var model = new RoomTypeDetailViewModel
        {
            MaLoai = result.Data.MaLoai, TenLoai = result.Data.TenLoai, SoNguoiTieuChuan = result.Data.SoNguoiTieuChuan,
            DonGia = result.Data.DonGia, PhuThu = result.Data.PhuThu,
            Trang = Math.Max(trang, 1), Sao = DanhGiaHelper.ChuanHoaSao(sao), SapXep = DanhGiaHelper.ChuanHoaSapXep(sapXep)
        };

        // Dữ liệu PHỤ từ MongoDB: gọi song song, lỗi/timeout thì chỉ ẩn khối tương ứng (trang vẫn 200).
        var qs = new StringBuilder($"?page={model.Trang}&pageSize={DanhGiaHelper.KichThuocTrang}&sort={model.SapXep}");
        if (model.Sao is { } s) qs.Append("&minRating=").Append(s);
        var tHoSo = VoiGioiHan(_apiClient.GetAsync<RoomTypeProfileViewModel>($"api/v1/room-types/{maUrl}/profile"), GioiHanPhu);
        var tStats = VoiGioiHan(_apiClient.GetAsync<ReviewStatsViewModel>($"api/v1/room-types/{maUrl}/reviews/stats"), GioiHanPhu);
        var tList = VoiGioiHan(_apiClient.GetAsync<ReviewPageViewModel>($"api/v1/room-types/{maUrl}/reviews{qs}"), GioiHanPhu);
        await Task.WhenAll(tHoSo, tStats, tList);

        var hoSo = await tHoSo; var stats = await tStats; var ds = await tList;
        model.HoSo = hoSo is { Success: true } ? hoSo.Data : null;       // 404 (chưa có hồ sơ) hoặc 503 → ẩn khối
        model.ThongKe = stats is { Success: true } ? stats.Data : null;
        model.DanhGia = ds is { Success: true } ? ds.Data : null;
        model.DanhGiaLoi = stats is not { Success: true } || ds is not { Success: true };
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Faq(string? q)
    {
        q = q?.Trim();
        if (q is { Length: > 100 }) q = q[..100];
        var model = new FaqPageViewModel { Q = q };
        var url = string.IsNullOrEmpty(q) ? "api/v1/faqs/search" : $"api/v1/faqs/search?q={Uri.EscapeDataString(q)}";
        var r = await VoiGioiHan(_apiClient.GetAsync<List<FaqViewModel>>(url), GioiHanPhu);
        if (r is { Success: true })
            model.Items = r.Data ?? new List<FaqViewModel>();
        else
            model.ThongBaoLoi = "Tạm thời chưa tải được câu hỏi thường gặp. Bạn có thể gọi hotline 1900 0001 để được hỗ trợ.";
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Services()
    {
        var result = await _apiClient.GetAsync<List<ServiceViewModel>>("api/v1/services");

        if (!result.Success)
            _logger.LogWarning("Không lấy được danh sách dịch vụ từ API: {Message}", result.ErrorMessage);

        return View(result.Data ?? new List<ServiceViewModel>());
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int? code)
    {
        var ma = code is >= 400 and <= 599 ? code.Value : 500;
        return View(ErrorViewModel.Tu(ma, Activity.Current?.Id ?? HttpContext.TraceIdentifier));
    }
}
