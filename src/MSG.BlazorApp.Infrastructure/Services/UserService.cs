using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Authorization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Services;

public class UserService : IUserService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailJobService _emailJobService;
    private readonly ICurrentUserService _currentUserService;
    private readonly EmailSettings _emailSettings;
    private readonly ILogger<UserService> _logger;

    public UserService(
        UserManager<ApplicationUser> userManager,
        IEmailJobService emailJobService,
        ICurrentUserService currentUserService,
        IOptions<EmailSettings> emailSettings,
        ILogger<UserService> logger)
    {
        _userManager = userManager;
        _emailJobService = emailJobService;
        _currentUserService = currentUserService;
        _emailSettings = emailSettings.Value;
        _logger = logger;
    }

    public async Task<ServiceResult<List<UserDto>>> GetAllUsersAsync()
    {
        try
        {
            // AsNoTracking prevents the circuit-scoped DbContext from caching entities,
            // which would cause optimistic concurrency failures on later mutations when
            // Identity updates ConcurrencyStamp (e.g. on user login).
            var users = await _userManager.Users.AsNoTracking().ToListAsync();
            var dtos = new List<UserDto>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                dtos.Add(MapToDto(user, roles));
            }
            return ServiceResult<List<UserDto>>.Ok(dtos);
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<List<UserDto>>(_logger, ex, nameof(GetAllUsersAsync));
        }
    }

    public async Task<ServiceResult<UserDto>> GetUserByIdAsync(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user is null)
                return ServiceResult<UserDto>.Fail("User not found.");

            var roles = await _userManager.GetRolesAsync(user);
            return ServiceResult<UserDto>.Ok(MapToDto(user, roles));
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<UserDto>(_logger, ex, nameof(GetUserByIdAsync));
        }
    }

    public async Task<ServiceResult> CreateUserAsync(CreateUserRequest request)
    {
        try
        {
            var existing = await _userManager.FindByEmailAsync(request.Email);
            if (existing is not null)
                return ServiceResult.Fail("Email already in use.");

            var user = new ApplicationUser
            {
                UserName = request.Email,
                Email = request.Email,
                FirstName = request.FirstName,
                LastName = request.LastName,
                EmailConfirmed = true,
                IsActive = true
            };

            var result = await _userManager.CreateAsync(user);
            if (!result.Succeeded)
                return ServiceResult.Fail("Failed to create user.", result.Errors.Select(e => e.Description));

            await _userManager.AddToRoleAsync(user, request.Role);

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var setPasswordUrl = $"{_emailSettings.AppBaseUrl}/reset-password" +
                                 $"?email={Uri.EscapeDataString(user.Email!)}" +
                                 $"&token={Uri.EscapeDataString(token)}";

            var displayName = $"{request.FirstName} {request.LastName}".Trim();
            _emailJobService.EnqueueWelcomeEmail(user.Email!, displayName, "es", setPasswordUrl);

            return ServiceResult.Ok("User created.");
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(CreateUserAsync));
        }
    }

    public async Task<ServiceResult> UpdateUserAsync(UpdateUserRequest request)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(request.Id);
            if (user is null)
                return ServiceResult.Fail("User not found.");

            var roleCheck = await CanCurrentUserModifyTargetUserAsync(user);
            if (!roleCheck.Success)
                return roleCheck;

            user.FirstName = request.FirstName;
            user.LastName = request.LastName;
            user.Email = request.Email;
            user.UserName = request.Email;
            user.Address = request.Address;
            user.ZipCode = request.ZipCode;
            user.Country = request.Country;
            user.BirthDate = request.BirthDate;
            user.IsActive = request.IsActive;

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
                return ServiceResult.Fail("Failed to update user.", updateResult.Errors.Select(e => e.Description));

            var currentRoles = await _userManager.GetRolesAsync(user);
            await _userManager.RemoveFromRolesAsync(user, currentRoles);
            await _userManager.AddToRoleAsync(user, request.Role);

            return ServiceResult.Ok("User updated.");
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateUserAsync));
        }
    }

    public async Task<ServiceResult> DeleteUserAsync(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user is null)
                return ServiceResult.Fail("User not found.");

            var result = await _userManager.DeleteAsync(user);
            if (!result.Succeeded)
                return ServiceResult.Fail("Failed to delete user.", result.Errors.Select(e => e.Description));

            return ServiceResult.Ok("User deleted.");
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteUserAsync));
        }
    }

    public async Task<ServiceResult> ToggleActiveAsync(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user is null)
                return ServiceResult.Fail("User not found.");

            var roleCheck = await CanCurrentUserModifyTargetUserAsync(user);
            if (!roleCheck.Success)
                return roleCheck;

            user.IsActive = !user.IsActive;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
                return ServiceResult.Fail("Failed to update user.", result.Errors.Select(e => e.Description));

            return ServiceResult.Ok(user.IsActive ? "User activated." : "User deactivated.");
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(ToggleActiveAsync));
        }
    }

    private async Task<ServiceResult> CanCurrentUserModifyTargetUserAsync(ApplicationUser targetUser)
    {
        var currentUserId = _currentUserService.UserId;
        if (string.IsNullOrEmpty(currentUserId))
            return ServiceResult.Ok(); // Let auth middleware handle unauthenticated

        // A user can always modify themselves
        if (currentUserId == targetUser.Id)
            return ServiceResult.Ok();

        // Current user roles come from claims (no DB round-trip on shared DbContext)
        var currentLevel = UserRoleLevel.GetLevel(_currentUserService.Roles);

        var targetRoles = await _userManager.GetRolesAsync(targetUser);
        var targetLevel = UserRoleLevel.GetLevel(targetRoles);

        return currentLevel >= targetLevel
            ? ServiceResult.Ok()
            : ServiceResult.Fail("Cannot modify a user with a higher role.");
    }

    private static UserDto MapToDto(ApplicationUser user, IList<string> roles) => new()
    {
        Id = user.Id,
        Email = user.Email ?? string.Empty,
        FirstName = user.FirstName,
        LastName = user.LastName,
        Avatar = user.Avatar,
        IsActive = user.IsActive,
        Roles = roles.ToList(),
        CreatedAt = user.CreatedAt
    };
}
