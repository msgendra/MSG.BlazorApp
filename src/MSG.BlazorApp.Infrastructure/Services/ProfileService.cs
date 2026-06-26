using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ProfileService : IProfileService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _env;

    private static readonly HashSet<string> AllowedContentTypes =
        ["image/jpeg", "image/png", "image/webp"];

    private static readonly Dictionary<string, string> ExtensionMap = new()
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp"
    };

    public ProfileService(UserManager<ApplicationUser> userManager, IWebHostEnvironment env)
    {
        _userManager = userManager;
        _env = env;
    }

    public async Task<ServiceResult<ProfileDto>> GetProfileAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult<ProfileDto>.Fail("User not found.");

        var roles = await _userManager.GetRolesAsync(user);
        return ServiceResult<ProfileDto>.Ok(MapToDto(user, roles));
    }

    public async Task<ServiceResult> UpdateProfileAsync(string userId, UpdateProfileRequest request)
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

    public async Task<ServiceResult> ChangePasswordAsync(string userId, ChangePasswordRequest request)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult.Fail("User not found.");

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        return result.Succeeded
            ? ServiceResult.Ok("Password changed.")
            : ServiceResult.Fail("Failed to change password.", result.Errors.Select(e => e.Description));
    }

    public async Task<ServiceResult<string>> UpdateAvatarAsync(
        string userId, Stream imageStream, string fileName, string contentType)
    {
        if (!AllowedContentTypes.Contains(contentType))
            return ServiceResult<string>.Fail("Unsupported image type. Use JPEG, PNG, or WebP.");

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult<string>.Fail("User not found.");

        var ext = ExtensionMap[contentType];
        var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "avatars");
        Directory.CreateDirectory(uploadsDir);

        var filePath = Path.Combine(uploadsDir, $"{userId}{ext}");
        await using (var fs = File.Create(filePath))
            await imageStream.CopyToAsync(fs);

        var relativeUrl = $"/uploads/avatars/{userId}{ext}";
        user.Avatar = relativeUrl;

        var result = await _userManager.UpdateAsync(user);
        return result.Succeeded
            ? ServiceResult<string>.Ok(relativeUrl, "Avatar updated.")
            : ServiceResult<string>.Fail("Failed to save avatar.", result.Errors.Select(e => e.Description));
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
        CreatedAt = user.CreatedAt
    };
}
