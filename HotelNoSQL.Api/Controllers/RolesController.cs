using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Domain;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.Roles;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1")]
[HasPermission(Permissions.QuanTriHeThong)]
public class RolesController : ControllerBase
{
    private readonly IRoleService _roleService;

    public RolesController(IRoleService roleService)
    {
        _roleService = roleService;
    }

    [HttpGet("roles")]
    public async Task<IActionResult> GetRoles()
        => Ok(ApiResponse<List<RoleDto>>.Ok(await _roleService.GetAllAsync()));

    [HttpGet("permissions")]
    public async Task<IActionResult> GetPermissions()
        => Ok(ApiResponse<List<PermissionDto>>.Ok(await _roleService.GetPermissionsAsync()));

    [HttpPost("roles")]
    public async Task<IActionResult> CreateRole([FromBody] RoleRequest request)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<RoleDto>.Ok(await _roleService.CreateAsync(request)));

    [HttpPost("roles/{maVaiTro:int}/preview")]
    public async Task<IActionResult> PreviewRole(int maVaiTro, [FromBody] RoleRequest request)
        => Ok(ApiResponse<RoleChangePreviewDto>.Ok(await _roleService.PreviewAsync(maVaiTro, request)));

    [HttpGet("roles/history")]
    public async Task<IActionResult> History([FromQuery] string? doiTuong)
        => Ok(ApiResponse<List<RoleHistoryEntryDto>>.Ok(await _roleService.GetHistoryAsync(doiTuong)));

    [HttpPut("roles/{maVaiTro:int}")]
    public async Task<IActionResult> UpdateRole(int maVaiTro, [FromBody] RoleRequest request)
        => Ok(ApiResponse<RoleDto>.Ok(await _roleService.UpdateAsync(maVaiTro, request)));

    [HttpGet("employees")]
    public async Task<IActionResult> GetEmployees()
        => Ok(ApiResponse<List<EmployeeDto>>.Ok(await _roleService.GetEmployeesAsync()));

    [HttpPost("employees")]
    public async Task<IActionResult> CreateEmployee([FromBody] CreateEmployeeRequest request)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<EmployeeDto>.Ok(await _roleService.CreateEmployeeAsync(request, CurrentUser.From(User))));

    [HttpPut("employees/{maNV}")]
    public async Task<IActionResult> UpdateEmployee(string maNV, [FromBody] UpdateEmployeeRequest request)
        => Ok(ApiResponse<EmployeeDto>.Ok(await _roleService.UpdateEmployeeAsync(maNV, request, CurrentUser.From(User))));

    [HttpPost("employees/{maNV}/lock")]
    public async Task<IActionResult> LockEmployee(string maNV, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AccountActionRequest? request = null)
        => Ok(ApiResponse<EmployeeAccountResultDto>.Ok(await _roleService.LockEmployeeAsync(maNV, CurrentUser.From(User), request?.LyDo)));

    [HttpPut("employees/{maNV}/roles")]
    public async Task<IActionResult> ChangeEmployeeRole(string maNV, [FromBody] ChangeEmployeeRoleRequest request)
        => Ok(ApiResponse<ChangeEmployeeRoleResultDto>.Ok(await _roleService.ChangeEmployeeRoleAsync(maNV, request, CurrentUser.From(User))));

    [HttpPost("employees/{maNV}/unlock")]
    public async Task<IActionResult> UnlockEmployee(string maNV, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AccountActionRequest? request = null)
        => Ok(ApiResponse<EmployeeAccountResultDto>.Ok(await _roleService.UnlockEmployeeAsync(maNV, CurrentUser.From(User), request?.LyDo)));

    [HttpPost("employees/{maNV}/delete")]
    public async Task<IActionResult> DeleteEmployee(string maNV, [FromBody] AccountActionRequest request)
        => Ok(ApiResponse<EmployeeAccountResultDto>.Ok(await _roleService.DeleteEmployeeAsync(maNV, CurrentUser.From(User), request?.LyDo)));

    [HttpPut("employees/{maNV}/password")]
    public async Task<IActionResult> ResetEmployeePassword(string maNV, [FromBody] ResetEmployeePasswordRequest request)
        => Ok(ApiResponse<EmployeeAccountResultDto>.Ok(await _roleService.ResetEmployeePasswordAsync(maNV, request, CurrentUser.From(User))));
}
