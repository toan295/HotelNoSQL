using HotelNoSQL.Web.Helpers;
using HotelNoSQL.Web.Models.Booking;
using HotelNoSQL.Web.Models.Home;
using HotelNoSQL.Web.Models.Review;
using HotelNoSQL.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Web.Controllers;

/// <summary>Viết / sửa / xóa đánh giá (MongoDB qua API). Yêu cầu khách đã đăng nhập; mọi lỗi từ API được hiển thị lại, không làm sập trang.</summary>
public class ReviewController : Controller
{
    private readonly ApiClient _apiClient;
    private readonly ILogger<ReviewController> _logger;

    public ReviewController(ApiClient apiClient, ILogger<ReviewController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    private IActionResult? YeuCauDangNhap()
        => _apiClient.IsLoggedIn ? null : RedirectToAction("Login", "Account", new { returnUrl = Request.Path + Request.QueryString });

    private static object? Criteria(ReviewFormViewModel m)
        => m.CoTieuChi ? new { cleanliness = m.SachSe, location = m.ViTri, service = m.PhucVu, value = m.DangGiaTien } : null;

    // ---------- Viết đánh giá ----------
    [HttpGet]
    public async Task<IActionResult> Create(string maPhieu, string maPhong)
    {
        if (YeuCauDangNhap() is { } dn) return dn;
        if (!MaThamChieu.HopLe(maPhieu) || !MaThamChieu.HopLe(maPhong)) return NotFound();

        var phieu = await _apiClient.GetAsync<BookingViewModel>($"api/v1/bookings/{Uri.EscapeDataString(maPhieu)}", requireAuth: true);
        if (!phieu.Success || phieu.Data is null) return phieu.KhongKetNoi ? StatusCode(503) : NotFound();

        var phong = phieu.Data.PhongDaGiu.FirstOrDefault(x => x.MaPhong == maPhong);
        if (phieu.Data.TrangThai != "DA_TRA_PHONG" || phong is null)
        {
            TempData["ErrorMessage"] = "Chỉ đánh giá được những phòng thuộc đơn đã trả phòng.";
            return RedirectToAction("Detail", "Booking", new { maPhieuDat = maPhieu });
        }
        return View(new ReviewFormViewModel { MaPhieu = maPhieu, MaPhong = maPhong, TenLoai = phong.LoaiHienThi });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ReviewFormViewModel model)
    {
        if (YeuCauDangNhap() is { } dn) return dn;
        if (!MaThamChieu.HopLe(model.MaPhieu) || !MaThamChieu.HopLe(model.MaPhong)) return NotFound();
        if (!ModelState.IsValid) return View(model);

        var body = new { maPhieuDat = model.MaPhieu, maPhong = model.MaPhong, rating = model.Rating, criteria = Criteria(model), comment = model.NhanXet };
        var result = await _apiClient.PostAsync<ReviewViewModel>("api/v1/reviews", body, requireAuth: true);

        if (result.Success)
        {
            TempData["SuccessMessage"] = "Cảm ơn bạn đã đánh giá! Đánh giá của bạn đã được đăng.";
            return RedirectToAction("Detail", "Booking", new { maPhieuDat = model.MaPhieu });
        }

        _logger.LogWarning("Gửi đánh giá lỗi {Ma}: {Message}", result.ErrorCode, result.ErrorMessage);
        if (result.ErrorCode == "DANH_GIA_DA_TON_TAI")
        {
            model.DaTonTai = true;
            ModelState.AddModelError(string.Empty, "Bạn đã đánh giá lượt ở này rồi. Bạn có thể xem hoặc sửa đánh giá trong mục \"Đánh giá của tôi\".");
        }
        else
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Không gửi được đánh giá. Vui lòng thử lại.");
        return View(model);
    }

    // ---------- Đánh giá của tôi ----------
    [HttpGet]
    public async Task<IActionResult> Mine()
    {
        if (YeuCauDangNhap() is { } dn) return dn;
        var result = await _apiClient.GetAsync<List<ReviewViewModel>>("api/v1/reviews/mine", requireAuth: true);
        if (!result.Success)
        {
            _logger.LogWarning("Không lấy được đánh giá của tôi: {Message}", result.ErrorMessage);
            ViewBag.Loi = result.ErrorMessage ?? "Tạm thời chưa tải được đánh giá của bạn.";
        }
        return View(result.Data ?? new List<ReviewViewModel>());
    }

    // ---------- Sửa ----------
    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        if (YeuCauDangNhap() is { } dn) return dn;
        if (!MaThamChieu.HopLe(id)) return NotFound();

        var mine = await _apiClient.GetAsync<List<ReviewViewModel>>("api/v1/reviews/mine", requireAuth: true);
        var r = mine.Data?.FirstOrDefault(x => x.Id == id);
        if (r is null)
        {
            if (!mine.Success) TempData["ErrorMessage"] = mine.ErrorMessage;
            return mine.Success ? NotFound() : RedirectToAction(nameof(Mine));
        }
        if (!DanhGiaHelper.ConTrong7Ngay(r.CreatedAt, DateTime.UtcNow))
        {
            TempData["ErrorMessage"] = $"Chỉ sửa được đánh giá trong {DanhGiaHelper.SoNgayDuocSua} ngày kể từ lúc đăng.";
            return RedirectToAction(nameof(Mine));
        }
        return View(new ReviewFormViewModel
        {
            Id = r.Id, TenLoai = r.RoomTypeId, MaPhieu = r.BookingRoomId.Split(':')[0], MaPhong = r.BookingRoomId.Contains(':') ? r.BookingRoomId.Split(':')[1] : "",
            Rating = r.Rating, SachSe = r.Criteria?.Cleanliness, ViTri = r.Criteria?.Location, PhucVu = r.Criteria?.Service, DangGiaTien = r.Criteria?.Value, NhanXet = r.Comment
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, ReviewFormViewModel model)
    {
        if (YeuCauDangNhap() is { } dn) return dn;
        if (!MaThamChieu.HopLe(id)) return NotFound();
        model.Id = id;
        if (!ModelState.IsValid) return View(model);

        var result = await _apiClient.PutAsync<ReviewViewModel>($"api/v1/reviews/{Uri.EscapeDataString(id)}",
            new { rating = model.Rating, criteria = Criteria(model), comment = model.NhanXet }, requireAuth: true);
        if (result.Success)
        {
            TempData["SuccessMessage"] = "Đã cập nhật đánh giá của bạn.";
            return RedirectToAction(nameof(Mine));
        }
        ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Không cập nhật được đánh giá. Vui lòng thử lại.");
        return View(model);
    }

    // ---------- Xóa ----------
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        if (YeuCauDangNhap() is { } dn) return dn;
        if (!MaThamChieu.HopLe(id)) return NotFound();
        var result = await _apiClient.DeleteAsync<object>($"api/v1/reviews/{Uri.EscapeDataString(id)}", requireAuth: true);
        if (result.Success) TempData["SuccessMessage"] = "Đã xóa đánh giá.";
        else TempData["ErrorMessage"] = result.ErrorMessage ?? "Không xóa được đánh giá. Vui lòng thử lại.";
        return RedirectToAction(nameof(Mine));
    }
}
