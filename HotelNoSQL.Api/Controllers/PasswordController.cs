using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class PasswordController : ControllerBase
{
    public const string RateLimitPolicy = "forgot-password";

    private readonly IPasswordService _passwordService;

    public PasswordController(IPasswordService passwordService)
    {
        _passwordService = passwordService;
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        var result = await _passwordService.ForgotPasswordAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString());
        return Ok(ApiResponse<ForgotPasswordResultDto>.Ok(result));
    }

    [HttpPost("forgot-password/verify")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<IActionResult> VerifyResetCode([FromBody] VerifyResetCodeRequest request)
        => Ok(ApiResponse<VerifyResetCodeResultDto>.Ok(await _passwordService.XacNhanMaAsync(request)));

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        await _passwordService.ResetPasswordAsync(request);
        return Ok(new ApiResponse<object?> { Success = true, Data = null });
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var tenDangNhap = User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        await _passwordService.ChangePasswordAsync(tenDangNhap, request);
        return Ok(new ApiResponse<object?> { Success = true, Data = null });
    }
}
