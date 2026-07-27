using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Security;
using MSG.BlazorApp.Infrastructure.Services;
using MSG.BlazorApp.Infrastructure.Settings;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Services;

public class AuthServiceTests
{
    private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
    private readonly Mock<SignInManager<ApplicationUser>> _signInManagerMock;
    private readonly Mock<IEmailJobService> _emailJobServiceMock;
    private readonly IRequestThrottle _throttle = new MemoryCacheRequestThrottle(new MemoryCache(new MemoryCacheOptions()));
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _userManagerMock = MockHelpers.CreateUserManager();
        _signInManagerMock = MockHelpers.CreateSignInManager(_userManagerMock);
        _emailJobServiceMock = new Mock<IEmailJobService>();
        var emailSettings = Options.Create(new EmailSettings { AppBaseUrl = "https://localhost:5001" });
        _sut = new AuthService(
            _userManagerMock.Object,
            _signInManagerMock.Object,
            _emailJobServiceMock.Object,
            emailSettings,
            _throttle,
            new Mock<IHttpContextAccessor>().Object,
            NullLogger<AuthService>.Instance);
    }

    [Fact]
    public async Task LoginAsync_ReturnsFailure_WhenUserNotFound()
    {
        _userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.LoginAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Invalid email or password.");
    }

    [Fact]
    public async Task LoginAsync_ReturnsFailure_WhenUserIsInactive()
    {
        var user = new ApplicationUser { Email = "x@x.com", IsActive = false };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);

        var result = await _sut.LoginAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task LoginAsync_ReturnsSuccess_WhenCredentialsValid()
    {
        var user = new ApplicationUser { Email = "x@x.com", IsActive = true };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);
        _signInManagerMock.Setup(m => m.PasswordSignInAsync(user, "pass", false, true))
            .ReturnsAsync(SignInResult.Success);

        var result = await _sut.LoginAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task LoginAsync_ReturnsLockedOut_WhenAccountLocked()
    {
        var user = new ApplicationUser { Email = "x@x.com", IsActive = true };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);
        _signInManagerMock.Setup(m => m.PasswordSignInAsync(user, "pass", false, true))
            .ReturnsAsync(SignInResult.LockedOut);

        var result = await _sut.LoginAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("locked");
    }

    [Fact]
    public async Task RegisterAsync_ReturnsFailure_WhenEmailAlreadyExists()
    {
        var existing = new ApplicationUser { Email = "x@x.com" };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(existing);

        var result = await _sut.RegisterAsync(new RegisterRequest
        {
            Email = "x@x.com", Password = "P@ssword1", FirstName = "A", LastName = "B",
            ConfirmPassword = "P@ssword1"
        });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Email already in use.");
    }

    [Fact]
    public async Task RegisterAsync_ReturnsSuccess_WhenValidRequest()
    {
        _userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);
        _userManagerMock.Setup(m => m.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.AddToRoleAsync(It.IsAny<ApplicationUser>(), "User"))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _sut.RegisterAsync(new RegisterRequest
        {
            Email = "new@x.com", Password = "P@ssword1", FirstName = "A", LastName = "B",
            ConfirmPassword = "P@ssword1"
        });

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task ValidateCredentialsAsync_ReturnsFailure_WhenUserNotFound()
    {
        _userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.ValidateCredentialsAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Invalid email or password.");
    }

    [Fact]
    public async Task ValidateCredentialsAsync_ReturnsFailure_WhenUserIsInactive()
    {
        var user = new ApplicationUser { Email = "x@x.com", IsActive = false };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);

        var result = await _sut.ValidateCredentialsAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task ValidateCredentialsAsync_ReturnsFailure_WhenUserIsLockedOut()
    {
        var user = new ApplicationUser { Email = "x@x.com", IsActive = true };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.IsLockedOutAsync(user)).ReturnsAsync(true);

        var result = await _sut.ValidateCredentialsAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("locked");
    }

    [Fact]
    public async Task ValidateCredentialsAsync_ReturnsFailure_WhenPasswordInvalid()
    {
        var user = new ApplicationUser { Email = "x@x.com", IsActive = true };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.IsLockedOutAsync(user)).ReturnsAsync(false);
        _userManagerMock.Setup(m => m.CheckPasswordAsync(user, "wrong")).ReturnsAsync(false);
        _userManagerMock.Setup(m => m.AccessFailedAsync(user)).ReturnsAsync(IdentityResult.Success);

        var result = await _sut.ValidateCredentialsAsync(new LoginRequest { Email = "x@x.com", Password = "wrong" });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Invalid email or password.");
    }

    [Fact]
    public async Task ValidateCredentialsAsync_ReturnsSuccess_WhenCredentialsValid()
    {
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com", IsActive = true };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.IsLockedOutAsync(user)).ReturnsAsync(false);
        _userManagerMock.Setup(m => m.CheckPasswordAsync(user, "pass")).ReturnsAsync(true);
        _userManagerMock.Setup(m => m.ResetAccessFailedCountAsync(user)).ReturnsAsync(IdentityResult.Success);

        var result = await _sut.ValidateCredentialsAsync(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Success.Should().BeTrue();
        result.Data.Should().Be("user-1");
    }

    [Fact]
    public async Task ValidateCredentialsAsync_ReturnsFailure_AfterTooManyAttemptsFromSameClient()
    {
        _userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);

        for (var i = 0; i < 10; i++)
            await _sut.ValidateCredentialsAsync(new LoginRequest { Email = $"user{i}@x.com", Password = "pass" });

        var result = await _sut.ValidateCredentialsAsync(new LoginRequest { Email = "one-more@x.com", Password = "pass" });

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Too many attempts");
    }

    [Fact]
    public async Task ForgotPasswordAsync_ReturnsOk_WhenUserNotFound()
    {
        _userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "ghost@x.com" });

        result.Success.Should().BeTrue();
        result.Message.Should().Contain("If an account exists");
    }

    [Fact]
    public async Task ForgotPasswordAsync_EnqueuesPasswordResetEmail_WhenUserExists()
    {
        var user = new ApplicationUser { Email = "x@x.com" };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.GeneratePasswordResetTokenAsync(user)).ReturnsAsync("token123");

        await _sut.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "x@x.com" });

        _emailJobServiceMock.Verify(e => e.EnqueuePasswordResetEmail(
            "x@x.com",
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string>()), Times.Once);
    }
}
