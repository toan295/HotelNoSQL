using HotelNoSQL.Web.Helpers;
using HotelNoSQL.Web.Models.Payment;
using HotelNoSQL.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Web.Controllers;

public class PaymentController : Controller
{
    private readonly ApiClient _apiClient;

    public PaymentController(ApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(string maPhieuDat)
    {
        if (!_apiClient.IsLoggedIn)
            return RedirectToAction("Login", "Account");

        var result = await ChongGuiTrung.ChayAsync(
            $"{HttpContext.Session.Id}|THANH_TOAN|{maPhieuDat}",
            () => _apiClient.PostAsync<TransferViewModel>("api/v1/payments/transfers",
                new { loaiThamChieu = "DAT_COC", maThamChieu = maPhieuDat }, requireAuth: true));

        if (!result.Success || result.Data is null)
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Không tạo được yêu cầu chuyển khoản.";
            return RedirectToAction("Confirmation", "Booking", new { maPhieuDat });
        }

        return RedirectToAction(nameof(Transfer), new { maGiaoDich = result.Data.MaGiaoDich });
    }

    [HttpGet]
    public async Task<IActionResult> Transfer(string maGiaoDich)
    {
        if (!_apiClient.IsLoggedIn)
            return RedirectToAction("Login", "Account", new { returnUrl = Url.Action(nameof(Transfer), new { maGiaoDich }) });

        var maUrl = MaThamChieu.DoanDuongDan(maGiaoDich);
        if (maUrl is null)
            return NotFound();

        var result = await _apiClient.GetAsync<TransferViewModel>($"api/v1/payments/transfers/{maUrl}", requireAuth: true);
        if (!result.Success || result.Data is null)
            return result.KhongKetNoi ? StatusCode(503) : NotFound();

        return View(result.Data);
    }

    [HttpGet]
    public async Task<IActionResult> Status(string maGiaoDich)
    {
        if (!_apiClient.IsLoggedIn)
            return Unauthorized();

        var maUrl = MaThamChieu.DoanDuongDan(maGiaoDich);
        if (maUrl is null)
            return NotFound();

        var result = await _apiClient.GetAsync<TransferViewModel>($"api/v1/payments/transfers/{maUrl}", requireAuth: true);
        if (!result.Success || result.Data is null)
            return StatusCode(result.StatusCode == 0 ? 502 : result.StatusCode);

        return Json(new { trangThai = result.Data.TrangThai, soGiayConLai = result.Data.SoGiayConLai });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SimulatePaid(string maGiaoDich)
    {
        if (!_apiClient.IsLoggedIn)
            return RedirectToAction("Login", "Account");

        var maUrl = MaThamChieu.DoanDuongDan(maGiaoDich);
        if (maUrl is null)
            return NotFound();

        var result = await _apiClient.PostAsync<TransferViewModel>($"api/v1/payments/transfers/{maUrl}/simulate-paid", null, requireAuth: true);
        if (!result.Success)
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Không ghi nhận được khoản chuyển khoản thử nghiệm.";

        return RedirectToAction(nameof(Transfer), new { maGiaoDich });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(string maGiaoDich, string maPhieuDat)
    {
        if (!_apiClient.IsLoggedIn)
            return RedirectToAction("Login", "Account");

        var maUrl = MaThamChieu.DoanDuongDan(maGiaoDich);
        if (maUrl is null || !MaThamChieu.HopLe(maPhieuDat))
            return NotFound();

        var result = await _apiClient.PostAsync<TransferViewModel>($"api/v1/payments/transfers/{maUrl}/cancel", null, requireAuth: true);
        if (!result.Success)
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Không hủy được giao dịch.";

        return RedirectToAction("Confirmation", "Booking", new { maPhieuDat });
    }
}
