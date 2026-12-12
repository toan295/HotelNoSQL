using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using HotelNoSQL.Api.Auditing;
using HotelNoSQL.Domain;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.Middlewares;

public class AuditLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AuditLoggingMiddleware> _logger;

    private static readonly string[] PhuongThucCanGhi = { "POST", "PUT", "PATCH", "DELETE" };

    public AuditLoggingMiddleware(RequestDelegate next, ILogger<AuditLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, HotelNoSQLDbContext db, IAuditTrail audit)
    {
        Exception? loi = null;
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            loi = ex;
            var (status, ma) = ex switch
            {
                ApiException a => (a.StatusCode, a.Code),
                DbUpdateException { InnerException: Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 } } => (StatusCodes.Status409Conflict, "DU_LIEU_DA_TON_TAI"),
                _ => (StatusCodes.Status500InternalServerError, "LOI_HE_THONG")
            };
            context.Items["MaLoiApi"] = ma;
            if (ex is ApiException apiEx) context.Items["ThongBaoLoiApi"] = apiEx.Message;
            context.Response.StatusCode = status;
        }

        try { await GhiAsync(context, db, audit); }
        finally
        {
            if (loi is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(loi).Throw();
        }
    }

    private async Task GhiAsync(HttpContext context, HotelNoSQLDbContext db, IAuditTrail audit)
    {
        var thanhCong = context.Response.StatusCode is >= 200 and < 300;
        if (!NenGhiLog(context)) return;
        if (thanhCong && audit.DaGhi) return;

        var tenDangNhap = context.User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(tenDangNhap)) return;

        try
        {
            string? maLoi = null;
            if (!thanhCong)
            {
                (audit as AuditTrail)?.LayHangCho();
                db.ChangeTracker.Clear();
                maLoi = context.Items.TryGetValue("MaLoiApi", out var m) ? m as string : null;
            }
            var status = context.Response.StatusCode;
            db.NhatKyThaoTacs.Add(new NhatKyThaoTac
            {
                MaTaiKhoan = tenDangNhap,
                HanhDong = $"{context.Request.Method}_{context.Request.Path}",
                DoiTuongTacDong = context.Request.Path.Value is { Length: > 100 } p ? p[..100] : context.Request.Path.Value,
                ThoiGian = DateTime.Now,
                DiaChiIP = context.Connection.RemoteIpAddress?.ToString(),
                KetQua = thanhCong ? "THANH_CONG" : status == StatusCodes.Status403Forbidden ? "TU_CHOI" : "THAT_BAI",
                MaLoi = thanhCong ? null : (maLoi ?? $"HTTP_{status}"),
                ChiTiet = thanhCong ? null : $"httpStatus={status}; maLoi={maLoi ?? "?"}" + (context.Items.TryGetValue("ThongBaoLoiApi", out var tb) && tb is string loiTb && loiTb.Length > 0 ? $"; thongBao={(loiTb.Length > 300 ? loiTb[..300] : loiTb)}" : "")
            });
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Khong ghi duoc audit log cho {Method} {Path}", context.Request.Method, context.Request.Path);
        }
    }

    private static bool LaYeuCauChiXem(string? duongDan)
    {
        var p = (duongDan ?? "").TrimEnd('/');
        return p.EndsWith("/preview-update", StringComparison.OrdinalIgnoreCase) || p.EndsWith("/preview", StringComparison.OrdinalIgnoreCase)
            || p.EndsWith("/quote", StringComparison.OrdinalIgnoreCase) || p.EndsWith("/check-duplicate", StringComparison.OrdinalIgnoreCase)
            || p.EndsWith("/restore-file-preview", StringComparison.OrdinalIgnoreCase) || p.EndsWith("/verify-file", StringComparison.OrdinalIgnoreCase)
            || p.EndsWith("/chatbot/ask", StringComparison.OrdinalIgnoreCase);
    }

    private static bool NenGhiLog(HttpContext context)
    {
        var status = context.Response.StatusCode;
        if (context.Request.Path.StartsWithSegments("/api/v1/auth")) return false;
        if (status == StatusCodes.Status403Forbidden) return context.User.Identity?.IsAuthenticated == true;
        if (!PhuongThucCanGhi.Contains(context.Request.Method)) return false;
        if (status is >= 200 and < 300) return !LaYeuCauChiXem(context.Request.Path.Value);
        if (status == StatusCodes.Status404NotFound && context.Items.ContainsKey("MaLoiApi")) return true;
        return status is >= 400 and not 401 and not 404 and not 405;
    }
}
