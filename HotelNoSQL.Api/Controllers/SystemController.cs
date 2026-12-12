using HotelNoSQL.Api.Authorization;
using HotelNoSQL.Domain;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.System;
using HotelNoSQL.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/system/backups")]
[HasPermission(Permissions.QuanTriHeThong)]
public class SystemController : ControllerBase
{
    private readonly IBackupService _backupService;

    public SystemController(IBackupService backupService)
    {
        _backupService = backupService;
    }

    [HttpPost]
    public async Task<IActionResult> Backup([FromBody] BackupRequest? request = null)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<BackupHistoryDto>.Ok(await _backupService.BackupAsync(request, CurrentUser.From(User))));

    [HttpGet]
    public async Task<IActionResult> GetHistory()
        => Ok(ApiResponse<List<BackupHistoryDto>>.Ok(await _backupService.GetHistoryAsync()));

    [HttpPost("{maLichSu:int}/verify")]
    public async Task<IActionResult> Verify(int maLichSu)
        => Ok(ApiResponse<BackupVerifyResultDto>.Ok(await _backupService.VerifyAsync(maLichSu, CurrentUser.From(User))));

    [HttpPost("verify-file")]
    public async Task<IActionResult> VerifyFile([FromBody] RestoreFileRequest request)
        => Ok(ApiResponse<BackupVerifyResultDto>.Ok(await _backupService.VerifyFileAsync(request, CurrentUser.From(User))));

    [HttpGet("settings")]
    public async Task<IActionResult> GetSettings()
        => Ok(ApiResponse<BackupSettingsDto>.Ok(await _backupService.GetSettingsAsync()));

    [HttpPost("{maLichSu:int}/restore")]
    public async Task<IActionResult> Restore(int maLichSu, [FromBody] RestoreRequest? request = null)
        => Ok(ApiResponse<BackupHistoryDto>.Ok(await _backupService.RestoreAsync(maLichSu, request ?? new RestoreRequest(), CurrentUser.From(User))));

    [HttpGet("{maLichSu:int}/restore-preview")]
    public async Task<IActionResult> RestorePreview(int maLichSu)
        => Ok(ApiResponse<RestorePreviewDto>.Ok(await _backupService.PreviewRestoreAsync(maLichSu, null, CurrentUser.From(User))));

    [HttpPost("restore-file-preview")]
    public async Task<IActionResult> RestoreFilePreview([FromBody] RestoreFileRequest request)
        => Ok(ApiResponse<RestorePreviewDto>.Ok(await _backupService.PreviewRestoreAsync(null, request, CurrentUser.From(User))));

    [HttpPost("restore-file")]
    public async Task<IActionResult> RestoreFromFile([FromBody] RestoreFileRequest request)
        => Ok(ApiResponse<BackupHistoryDto>.Ok(await _backupService.RestoreFromFileAsync(request, CurrentUser.From(User))));
}
