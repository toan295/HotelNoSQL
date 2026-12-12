using HotelNoSQL.Web.Helpers;
using HotelNoSQL.Web.Models.Booking;
using HotelNoSQL.Web.Models.Home;
using HotelNoSQL.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Web.Controllers;

public class BookingController : Controller
{
    private readonly ApiClient _apiClient;
    private readonly ILogger<BookingController> _logger;

    public BookingController(ApiClient apiClient, ILogger<BookingController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Book(string maLoai)
    {
        if (string.IsNullOrWhiteSpace(maLoai))
            return RedirectToAction("Search", "Home");

        if (!_apiClient.IsLoggedIn)
            return RedirectToAction("Login", "Account", new { returnUrl = Url.Action(nameof(Book), new { maLoai }) });

        var maLoaiUrl = MaThamChieu.DoanDuongDan(maLoai);
        if (maLoaiUrl is null)
            return NotFound();

        var roomTypeResult = await _apiClient.GetAsync<RoomTypeViewModel>($"api/v1/room-types/{maLoaiUrl}");
        if (!roomTypeResult.Success || roomTypeResult.Data is null)
            return roomTypeResult.KhongKetNoi ? StatusCode(503) : NotFound();

        var model = new BookViewModel
        {
            MaLoai = roomTypeResult.Data.MaLoai,
            TenLoai = roomTypeResult.Data.TenLoai,
            DonGia = roomTypeResult.Data.DonGia,
            SoKhach = 1
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(BookViewModel model)
    {
        if (!_apiClient.IsLoggedIn)
            return RedirectToAction("Login", "Account");

        if (!MaThamChieu.HopLe(model.MaLoai))
            return NotFound();

        if (model.NgayNhan.HasValue && model.NgayTra.HasValue && model.NgayTra <= model.NgayNhan)
            ModelState.AddModelError(nameof(model.NgayTra), "Ngày trả phải sau ngày nhận.");

        if (!ModelState.IsValid)
        {
            await NapLaiThongTinLoaiPhong(model);
            return View(model);
        }

        var body = new
        {
            loaiDatPhong = "CA_NHAN",
            ngayDonDuKien = model.NgayNhan!.Value.ToString("yyyy-MM-dd"),
            ngayTraDuKien = model.NgayTra!.Value.ToString("yyyy-MM-dd"),
            soKhach = model.SoKhach,
            phongCanDat = new[] { new { maLoai = model.MaLoai, soLuong = 1 } }
        };

        var result = await ChongGuiTrung.ChayAsync(
            $"{HttpContext.Session.Id}|{model.MaLoai}|{body.ngayDonDuKien}|{body.ngayTraDuKien}|{model.SoKhach}",
            () => _apiClient.PostAsync<BookingViewModel>("api/v1/bookings", body, requireAuth: true));

        if (!result.Success)
        {
            var truong = result.ErrorField == "soKhach" ? nameof(model.SoKhach) : string.Empty;
            ModelState.AddModelError(truong, result.ErrorMessage ?? "Đặt phòng thất bại.");
            await NapLaiThongTinLoaiPhong(model);
            return View(model);
        }

        return RedirectToAction(nameof(Confirmation), new { maPhieuDat = result.Data!.MaPhieuDat });
    }

    private async Task NapLaiThongTinLoaiPhong(BookViewModel model)
    {
        var roomTypeResult = await _apiClient.GetAsync<RoomTypeViewModel>($"api/v1/room-types/{Uri.EscapeDataString(model.MaLoai)}");
        if (roomTypeResult.Success && roomTypeResult.Data is not null)
        {
            model.TenLoai = roomTypeResult.Data.TenLoai;
            model.DonGia = roomTypeResult.Data.DonGia;
        }
    }

    [HttpGet]
    public async Task<IActionResult> BookGroup()
    {
        if (!_apiClient.IsLoggedIn)
            return RedirectToAction("Login", "Account", new { returnUrl = Url.Action(nameof(BookGroup)) });

        var model = new BookGroupViewModel();
        await NapDanhSachLoaiPhong(model);
        model.PhongCanDat.Add(new BookGroupRoomLineViewModel());
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BookGroup(BookGroupViewModel model)
    {
        if (!_apiClient.IsLoggedIn)
            return RedirectToAction("Login", "Account");

        if (model.NgayNhan.HasValue && model.NgayTra.HasValue && model.NgayTra <= model.NgayNhan)
            ModelState.AddModelError(nameof(model.NgayTra), "Ngày trả phải sau ngày nhận.");

        var dongHopLe = model.PhongCanDat
            .Where(dong => !string.IsNullOrWhiteSpace(dong.MaLoai) && dong.SoLuong > 0)
            .ToList();

        if (dongHopLe.Count == 0)
            ModelState.AddModelError(string.Empty, "Vui lòng chọn ít nhất 1 loại phòng.");

        if (!ModelState.IsValid)
        {
            await NapDanhSachLoaiPhong(model);
            return View(model);
        }

        var body = new
        {
            loaiDatPhong = "DOAN",
            ngayDonDuKien = model.NgayNhan!.Value.ToString("yyyy-MM-dd"),
            ngayTraDuKien = model.NgayTra!.Value.ToString("yyyy-MM-dd"),
            soKhach = model.SoKhach,
            phongCanDat = dongHopLe.Select(dong => new { maLoai = dong.MaLoai, soLuong = dong.SoLuong })
        };

        var dongKhoa = string.Join(",", dongHopLe.OrderBy(d => d.MaLoai, StringComparer.Ordinal).Select(d => $"{d.MaLoai}x{d.SoLuong}"));
        var result = await ChongGuiTrung.ChayAsync(
            $"{HttpContext.Session.Id}|DOAN|{body.ngayDonDuKien}|{body.ngayTraDuKien}|{model.SoKhach}|{dongKhoa}",
            () => _apiClient.PostAsync<BookingViewModel>("api/v1/bookings", body, requireAuth: true));

        if (!result.Success)
        {
            var truong = result.ErrorField == "soKhach" ? nameof(model.SoKhach) : string.Empty;
            ModelState.AddModelError(truong, result.ErrorMessage ?? "Đặt phòng thất bại.");
            await NapDanhSachLoaiPhong(model);
            return View(model);
        }

        return RedirectToAction(nameof(Confirmation), new { maPhieuDat = result.Data!.MaPhieuDat });
    }

    private async Task NapDanhSachLoaiPhong(BookGroupViewModel model)
    {
        var result = await _apiClient.GetAsync<List<RoomTypeViewModel>>("api/v1/room-types");
        model.DanhSachLoaiPhong = result.Data ?? new List<RoomTypeViewModel>();
    }

    [HttpGet]
    public async Task<IActionResult> Confirmation(string maPhieuDat)
    {
        if (!_apiClient.IsLoggedIn)
            return RedirectToAction("Login", "Account", new { returnUrl = Url.Action(nameof(Confirmation), new { maPhieuDat }) });

        var maUrl = MaThamChieu.DoanDuongDan(maPhieuDat);
        if (maUrl is null)
            return NotFound();

        var result = await _apiClient.GetAsync<BookingViewModel>($"api/v1/bookings/{maUrl}", requireAuth: true);
        if (!result.Success || result.Data is null)
            return result.KhongKetNoi ? StatusCode(503) : NotFound();

        return View(result.Data);
    }

    [HttpGet]
    public async Task<IActionResult> MyBookings()
    {
        if (!_apiClient.IsLoggedIn)
            return RedirectToAction("Login", "Account", new { returnUrl = Url.Action(nameof(MyBookings)) });

        var result = await _apiClient.GetAsync<List<BookingSummaryViewModel>>("api/v1/bookings/me", requireAuth: true);

        if (!result.Success)
            _logger.LogWarning("Không lấy được lịch sử đặt phòng: {Message}", result.ErrorMessage);

        return View(result.Data ?? new List<BookingSummaryViewModel>());
    }

    [HttpGet]
    public async Task<IActionResult> Detail(string maPhieuDat)
    {
        if (!_apiClient.IsLoggedIn)
            return RedirectToAction("Login", "Account", new { returnUrl = Url.Action(nameof(Detail), new { maPhieuDat }) });

        var maUrl = MaThamChieu.DoanDuongDan(maPhieuDat);
        if (maUrl is null)
            return NotFound();

        var result = await _apiClient.GetAsync<BookingViewModel>($"api/v1/bookings/{maUrl}", requireAuth: true);
        if (!result.Success || result.Data is null)
            return result.KhongKetNoi ? StatusCode(503) : NotFound();

        return View(result.Data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(string maPhieuDat)
    {
        if (!_apiClient.IsLoggedIn)
            return RedirectToAction("Login", "Account");

        var maUrl = MaThamChieu.DoanDuongDan(maPhieuDat);
        if (maUrl is null)
            return NotFound();

        var result = await _apiClient.PostAsync<CancelResultViewModel>($"api/v1/bookings/{maUrl}/cancel", new { }, requireAuth: true);

        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.ErrorCode == "KHONG_THE_HUY_DA_NHAN_PHONG"
                ? "Đơn đã được nhận phòng, vui lòng liên hệ trực tiếp khách sạn để được hỗ trợ."
                : result.ErrorMessage ?? "Hủy đặt phòng thất bại.";
        }
        else if (result.Data is not null)
        {
            TempData["SuccessMessage"] = !result.Data.DaThuCoc
                ? "Hủy đặt phòng thành công. Đơn chưa thanh toán tiền cọc nên không có khoản nào cần hoàn hay bị giữ lại."
                : result.Data.HoanCoc
                    ? $"Hủy đặt phòng thành công. Bạn sẽ được hoàn cọc {result.Data.SoTienHoan.ToVnd()}."
                    : "Hủy đặt phòng thành công. Theo chính sách, đơn này không được hoàn cọc.";
        }

        return RedirectToAction(nameof(Detail), new { maPhieuDat });
    }
}
