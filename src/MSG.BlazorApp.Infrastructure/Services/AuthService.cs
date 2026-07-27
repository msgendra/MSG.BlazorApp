using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Security;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailJobService _emailJobService;
    private readonly IOptions<EmailSettings> _emailSettings;
    private readonly IRequestThrottle _throttle;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IEmailJobService emailJobService,
        IOptions<EmailSettings> emailSettings,
        IRequestThrottle throttle,
        IHttpContextAccessor httpContextAccessor,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailJobService = emailJobService;
        _emailSettings = emailSettings;
        _throttle = throttle;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    // Identity's own account lockout (5 failed attempts/15 min) only protects one known
    // account at a time -- this IP-keyed layer blunts credential stuffing across many
    // accounts, and registration/forgot-password spam, neither of which lockout covers.
    private string ClientIp =>
        _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    public async Task<ServiceResult> LoginAsync(LoginRequest request)
    {
        if (!_throttle.IsAllowed($"login:{ClientIp}", maxAttempts: 10, TimeSpan.FromMinutes(5)))
            return ServiceResult.Fail("Too many attempts. Try again later.");

        try
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user is null || !user.IsActive)
                return ServiceResult.Fail("Invalid email or password.");

            var result = await _signInManager.PasswordSignInAsync(
                user, request.Password, request.RememberMe, lockoutOnFailure: true);

            if (result.Succeeded)
                return ServiceResult.Ok();

            if (result.IsLockedOut)
                return ServiceResult.Fail("Account is locked. Try again later.");

            return ServiceResult.Fail("Invalid email or password.");
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(LoginAsync));
        }
    }

    public async Task<ServiceResult<string>> ValidateCredentialsAsync(LoginRequest request)
    {
        if (!_throttle.IsAllowed($"login:{ClientIp}", maxAttempts: 10, TimeSpan.FromMinutes(5)))
            return ServiceResult<string>.Fail("Too many attempts. Try again later.");

        try
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user is null || !user.IsActive)
                return ServiceResult<string>.Fail("Invalid email or password.");

            if (await _userManager.IsLockedOutAsync(user))
                return ServiceResult<string>.Fail("Account is locked. Try again later.");

            if (!await _userManager.CheckPasswordAsync(user, request.Password))
            {
                await _userManager.AccessFailedAsync(user);
                if (await _userManager.IsLockedOutAsync(user))
                    return ServiceResult<string>.Fail("Account is locked. Try again later.");
                return ServiceResult<string>.Fail("Invalid email or password.");
            }

            await _userManager.ResetAccessFailedCountAsync(user);
            return ServiceResult<string>.Ok(user.Id);
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail<string>(_logger, ex, nameof(ValidateCredentialsAsync));
        }
    }

    public async Task<ServiceResult> RegisterAsync(RegisterRequest request)
    {
        if (!_throttle.IsAllowed($"register:{ClientIp}", maxAttempts: 5, TimeSpan.FromHours(1)))
            return ServiceResult.Fail("Too many attempts. Try again later.");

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
                LastName = request.LastName
            };

            var result = await _userManager.CreateAsync(user, request.Password);
            if (!result.Succeeded)
                return ServiceResult.Fail("Registration failed.", result.Errors.Select(e => e.Description));

            await _userManager.AddToRoleAsync(user, "User");
            return ServiceResult.Ok("Registration successful.");
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(RegisterAsync));
        }
    }

    public async Task<ServiceResult> ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        if (!_throttle.IsAllowed($"forgot-password:{ClientIp}", maxAttempts: 5, TimeSpan.FromMinutes(15)))
            return ServiceResult.Ok("If an account exists, a reset link has been sent.");

        try
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user is null)
                return ServiceResult.Ok("If an account exists, a reset link has been sent.");

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetLink = $"{_emailSettings.Value.AppBaseUrl}/reset-password?email={Uri.EscapeDataString(request.Email)}&token={Uri.EscapeDataString(token)}";
            var userSettings = UserSettingsSerializer.Deserialize(user.UserSettings);

            _emailJobService.EnqueuePasswordResetEmail(
                request.Email,
                user.FullName,
                resetLink,
                userSettings.CultureCode);

            return ServiceResult.Ok("If an account exists, a reset link has been sent.");
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(ForgotPasswordAsync));
        }
    }

    public async Task<ServiceResult> ResetPasswordAsync(ResetPasswordRequest request)
    {
        try
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user is null)
                return ServiceResult.Fail("Invalid request.");

            var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
            if (!result.Succeeded)
                return ServiceResult.Fail("Password reset failed.", result.Errors.Select(e => e.Description));

            return ServiceResult.Ok("Password reset successful.");
        }
        catch (Exception ex)
        {
            return ServiceExecution.LogAndFail(_logger, ex, nameof(ResetPasswordAsync));
        }
    }

    public async Task LogoutAsync() =>
        await _signInManager.SignOutAsync();
}
