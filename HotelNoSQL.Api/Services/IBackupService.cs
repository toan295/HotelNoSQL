using HotelNoSQL.Api.DTOs.System;

namespace HotelNoSQL.Api.Services;

public interface IBackupService
{
    Task<BackupHistoryDto> BackupAsync(BackupRequest? request, CurrentUser user);
    Task<List<BackupHistoryDto>> GetHistoryAsync();
    Task<BackupHistoryDto> RestoreAsync(int maLichSu, RestoreRequest request, CurrentUser user);
    Task<RestorePreviewDto> PreviewRestoreAsync(int? maLichSu, RestoreFileRequest? file, CurrentUser user);
    Task<BackupHistoryDto> RestoreFromFileAsync(RestoreFileRequest request, CurrentUser user);
    Task<BackupSettingsDto> GetSettingsAsync();

    Task<BackupVerifyResultDto> VerifyAsync(int maLichSu, CurrentUser user);

    Task<BackupVerifyResultDto> VerifyFileAsync(RestoreFileRequest request, CurrentUser user);
}
