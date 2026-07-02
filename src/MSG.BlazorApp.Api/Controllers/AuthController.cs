using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtTokenService _tokenService;

    public AuthController(
        IAuthService authService,
        UserManager<ApplicationUser> userManager,
        IJwtTokenService tokenService)
    {
        _authService = authService;
        _userManager = userManager;
        _tokenService = tokenService;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var validation = await _authService.ValidateCredentialsAsync(request);
        if (!validation.Success || validation.Data is null)
            return Unauthorized(new { message = validation.Message });

        var user = await _userManager.FindByIdAsync(validation.Data);
        if (user is null)
            return Unauthorized(new { message = "Invalid email or password." });

        var roles = await _userManager.GetRolesAsync(user);
        var (accessToken, expiresAtUtc) = _tokenService.GenerateToken(user, roles);

        return Ok(new LoginResponse(accessToken, expiresAtUtc));
    }
}

public record LoginResponse(string AccessToken, DateTime ExpiresAtUtc);
