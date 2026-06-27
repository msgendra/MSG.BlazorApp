using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Services;

public class ClaimsPrincipalFactorySettingsTests
{
    private readonly Mock<UserManager<ApplicationUser>> _userManager;
    private readonly Mock<RoleManager<ApplicationRole>> _roleManager;
    private readonly ApplicationUserClaimsPrincipalFactory _sut;
    private readonly AppDbContext _db;

    public ClaimsPrincipalFactorySettingsTests()
    {
        _userManager = MockHelpers.CreateUserManager();
        _roleManager = MockHelpers.CreateRoleManager();

        _userManager.Setup(m => m.GetUserIdAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync((ApplicationUser u) => u.Id);
        _userManager.Setup(m => m.GetUserNameAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync((ApplicationUser u) => u.UserName ?? string.Empty);
        _userManager.Setup(m => m.SupportsUserSecurityStamp).Returns(false);
        _userManager.Setup(m => m.SupportsUserClaim).Returns(false);
        _userManager.Setup(m => m.SupportsUserRole).Returns(false);
        _userManager.Setup(m => m.GetRolesAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync([]);

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _db = new AppDbContext(dbOptions, currentUser.Object);

        // RoleManager.Roles must point at the in-memory DB so ToListAsync works.
        _roleManager.Setup(m => m.Roles).Returns(_db.Roles);

        var dbFactory = new TestDbContextFactory(dbOptions, currentUser.Object);

        _sut = new ApplicationUserClaimsPrincipalFactory(
            _userManager.Object,
            _roleManager.Object,
            Options.Create(new IdentityOptions()),
            dbFactory);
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
            UserSettings = UserSettingsSerializer.Serialize(settings)
        };

        var principal = await _sut.CreateAsync(user);

        var json = principal.FindFirstValue(AppClaimTypes.UserSettings);
        json.Should().NotBeNull();
        var deserialized = UserSettingsSerializer.Deserialize(json);
        deserialized.Theme.Should().Be(ThemePreference.Rose);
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
        var deserialized = UserSettingsSerializer.Deserialize(json);
        deserialized.Theme.Should().Be(ThemePreference.Indigo);
        deserialized.IsDarkMode.Should().BeFalse();
        deserialized.SnackbarPosition.Should().Be(SnackbarPosition.TopRight);
    }

    [Fact]
    public async Task CreateAsync_WithCorruptUserSettings_AddsDefaultSettingsClaim()
    {
        var user = new ApplicationUser { Id = "u1", UserName = "u1", UserSettings = "NOT_VALID_JSON{{{" };
        _userManager.Setup(m => m.GetRolesAsync(user)).ReturnsAsync([]);
        _userManager.Setup(m => m.GetClaimsAsync(user)).ReturnsAsync([]);

        var principal = await _sut.CreateAsync(user);

        var json = principal.FindFirstValue(AppClaimTypes.UserSettings);
        json.Should().NotBeNull();
        var settings = UserSettingsSerializer.Deserialize(json);
        settings.Theme.Should().Be(ThemePreference.Indigo);
        settings.SnackbarPosition.Should().Be(SnackbarPosition.TopRight);
        settings.IsDarkMode.Should().BeFalse();
    }

    private sealed class TestDbContextFactory(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService currentUser) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options, currentUser);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default)
            => Task.FromResult(CreateDbContext());
    }
}
