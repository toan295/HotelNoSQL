using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Roles;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    public const string LoginRateLimitPolicy = "auth-login";
    public const string RegisterRateLimitPolicy = "auth-register";

    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RegisterRateLimitPolicy)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var result = await _authService.RegisterAsync(request);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<RegisterResultDto>.Ok(result));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(LoginRateLimitPolicy)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var result = await _authService.LoginAsync(request);
        return Ok(ApiResponse<LoginResultDto>.Ok(result));
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request)
    {
        var result = await _authService.RefreshAsync(request);
        return Ok(ApiResponse<RefreshResultDto>.Ok(result));
    }

    [HttpGet("permissions")]
    [Authorize]
    public async Task<IActionResult> GetMyPermissions([FromServices] IPermissionService permissionService)
    {
        return Ok(ApiResponse<MyPermissionsDto>.Ok(await permissionService.GetForAccountAsync(CurrentUser.From(User).TenDN)));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        var tenDangNhap = User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(tenDangNhap))
            await _authService.LogoutAsync(tenDangNhap);

        return Ok(new ApiResponse<object?> { Success = true, Data = null });
    }
}
