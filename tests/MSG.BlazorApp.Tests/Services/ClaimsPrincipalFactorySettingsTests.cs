using System.Security.Claims;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Services;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Services;

public class ClaimsPrincipalFactorySettingsTests
{
    private readonly Mock<UserManager<ApplicationUser>> _userManager;
    private readonly ApplicationUserClaimsPrincipalFactory _sut;

    public ClaimsPrincipalFactorySettingsTests()
    {
        _userManager = MockHelpers.CreateUserManager();
        var roleManager = MockHelpers.CreateRoleManager();

        _userManager.Setup(m => m.GetUserIdAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync((ApplicationUser u) => u.Id);
        _userManager.Setup(m => m.GetUserNameAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync((ApplicationUser u) => u.UserName ?? string.Empty);
        _userManager.Setup(m => m.SupportsUserSecurityStamp).Returns(false);
        _userManager.Setup(m => m.SupportsUserClaim).Returns(false);
        _userManager.Setup(m => m.SupportsUserRole).Returns(false);

        _sut = new ApplicationUserClaimsPrincipalFactory(
            _userManager.Object,
            roleManager.Object,
            Options.Create(new IdentityOptions()));
    }

    [Fact]
    public async Task CreateAsync_WithUserSettings_AddsDeserializedSettingsClaim()
    {
        var settings = new UserSettingsDto
        {
            Theme = ThemePreference.Rose,
            IsDarkMode = true,
            SnackbarPosition = SnackbarPosition.BottomRight
        };
        var user = new ApplicationUser
        {
            Id = "1",
            UserName = "test@example.com",
            UserSettings = JsonSerializer.Serialize(settings)
        };

        var principal = await _sut.CreateAsync(user);

        var json = principal.FindFirstValue(AppClaimTypes.UserSettings);
        json.Should().NotBeNull();
        var deserialized = JsonSerializer.Deserialize<UserSettingsDto>(json!);
        deserialized!.Theme.Should().Be(ThemePreference.Rose);
        deserialized.IsDarkMode.Should().BeTrue();
        deserialized.SnackbarPosition.Should().Be(SnackbarPosition.BottomRight);
    }

    [Fact]
    public async Task CreateAsync_WithNullUserSettings_AddsDefaultSettingsClaim()
    {
        var user = new ApplicationUser
        {
            Id = "1",
            UserName = "test@example.com",
            UserSettings = null
        };

        var principal = await _sut.CreateAsync(user);

        var json = principal.FindFirstValue(AppClaimTypes.UserSettings);
        json.Should().NotBeNull();
        var deserialized = JsonSerializer.Deserialize<UserSettingsDto>(json!);
        deserialized!.Theme.Should().Be(ThemePreference.Indigo);
        deserialized.IsDarkMode.Should().BeFalse();
        deserialized.SnackbarPosition.Should().Be(SnackbarPosition.TopRight);
    }
}
