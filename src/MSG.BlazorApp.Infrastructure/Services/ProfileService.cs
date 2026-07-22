using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ProfileService : IProfileService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _env;
    private readonly IImageService _imageService;
    private readonly ILogger<ProfileService> _logger;

    private static readonly HashSet<string> AllowedContentTypes =
        ["image/jpeg", "image/png", "image/webp"];

    public ProfileService(
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment env,
        IImageService imageService,
        ILogger<ProfileService> logger)
    {
        _userManager = userManager;
        _env = env;
        _imageService = imageService;
        _logger = logger;
    }

    public async Task<ServiceResult<ProfileDto>> GetProfileAsync(string userId)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null)
                return ServiceResult<ProfileDto>.Fail("User not found.");

            var roles = await _userManager.GetRolesAsync(user);
            return ServiceResult<ProfileDto>.Ok(MapToDto(user, roles));
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<ProfileDto>(_logger, ex, nameof(GetProfileAsync));
        }
    }

    public async Task<ServiceResult> UpdateProfileAsync(string userId, UpdateProfileRequest request)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null)
                return ServiceResult.Fail("User not found.");

            user.FirstName = request.FirstName;
            user.LastName = request.LastName;
            user.PhoneNumber = request.PhoneNumber;
            user.BirthDate = request.BirthDate;
            user.Address = request.Address;
            user.ZipCode = request.ZipCode;
            user.Country = request.Country;

            var result = await _userManager.UpdateAsync(user);
            return result.Succeeded
                ? ServiceResult.Ok("Profile updated.")
                : ServiceResult.Fail("Failed to update profile.", result.Errors.Select(e => e.Description));
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateProfileAsync));
        }
    }

    public async Task<ServiceResult> ChangePasswordAsync(string userId, ChangePasswordRequest request)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null)
                return ServiceResult.Fail("User not found.");

            var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
            return result.Succeeded
                ? ServiceResult.Ok("Password changed.")
                : ServiceResult.Fail("Failed to change password.", result.Errors.Select(e => e.Description));
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(ChangePasswordAsync));
        }
    }

    public async Task<ServiceResult<string>> UpdateAvatarAsync(
        string userId, Stream imageStream, string fileName, string contentType)
    {
        if (!AllowedContentTypes.Contains(contentType))
            return ServiceResult<string>.Fail("Unsupported image type. Use JPEG, PNG, or WebP.");

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult<string>.Fail("User not found.");

        try
        {
            Stream processedStream;
            try
            {
                processedStream = await _imageService.ProcessAvatarAsync(imageStream);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to process avatar image for user {UserId}", userId);
                return ServiceResult<string>.Fail("Could not process the image. Please try a different file.");
            }

            await using var _ = processedStream;

            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "avatars");
            Directory.CreateDirectory(uploadsDir);

            // Remove any previous avatar file (may have a different extension)
            foreach (var old in Directory.GetFiles(uploadsDir, $"{userId}.*"))
                File.Delete(old);

            var savedFile = $"{userId}.webp";
            await using (var fs = File.Create(Path.Combine(uploadsDir, savedFile)))
                await processedStream.CopyToAsync(fs);

            var relativeUrl = $"/uploads/avatars/{savedFile}?v={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
            user.Avatar = relativeUrl;

            var result = await _userManager.UpdateAsync(user);
            return result.Succeeded
                ? ServiceResult<string>.Ok(relativeUrl, "Avatar updated.")
                : ServiceResult<string>.Fail("Failed to save avatar.", result.Errors.Select(e => e.Description));
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<string>(_logger, ex, nameof(UpdateAvatarAsync));
        }
    }

    public async Task<ServiceResult> UpdateSettingsAsync(string userId, UpdateSettingsRequest request)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null)
                return ServiceResult.Fail("User not found.");

            var dto = new UserSettingsDto
            {
                Theme            = request.Theme,
                IsDarkMode       = request.IsDarkMode,
                SnackbarPosition = request.SnackbarPosition,
                FontFamily       = request.FontFamily,
                CultureCode      = request.CultureCode
            };

            user.UserSettings = UserSettingsSerializer.Serialize(dto);

            var result = await _userManager.UpdateAsync(user);
            return result.Succeeded
                ? ServiceResult.Ok("Settings updated.")
                : ServiceResult.Fail("Failed to update settings.", result.Errors.Select(e => e.Description));
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateSettingsAsync));
        }
    }

    private static ProfileDto MapToDto(ApplicationUser user, IList<string> roles) => new()
    {
        Id = user.Id,
        Email = user.Email ?? string.Empty,
        FirstName = user.FirstName,
        LastName = user.LastName,
        PhoneNumber = user.PhoneNumber,
        BirthDate = user.BirthDate,
        Address = user.Address,
        ZipCode = user.ZipCode,
        Country = user.Country,
        Avatar = user.Avatar,
        IsActive = user.IsActive,
        Roles = roles.ToList(),
        CreatedAt = user.CreatedAt,
        Settings = user.UserSettings is not null
            ? UserSettingsSerializer.Deserialize(user.UserSettings)
            : null
    };
}
