using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IProfileService
{
    Task<ServiceResult<ProfileDto>> GetProfileAsync(string userId);
    Task<ServiceResult> UpdateProfileAsync(string userId, UpdateProfileRequest request);
    Task<ServiceResult> ChangePasswordAsync(string userId, ChangePasswordRequest request);
    Task<ServiceResult<string>> UpdateAvatarAsync(string userId, Stream imageStream, string fileName, string contentType);
    Task<ServiceResult> UpdateSettingsAsync(string userId, UpdateSettingsRequest request);
}
