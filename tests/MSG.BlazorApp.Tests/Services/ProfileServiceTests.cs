using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Services;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Services;

public class ProfileServiceTests
{
    private readonly Mock<UserManager<ApplicationUser>> _userManager;
    private readonly Mock<IWebHostEnvironment> _env;
    private readonly Mock<IImageService> _imageService;
    private readonly ProfileService _sut;

    public ProfileServiceTests()
    {
        _userManager = MockHelpers.CreateUserManager();
        _env = new Mock<IWebHostEnvironment>();
        _imageService = new Mock<IImageService>();
        _sut = new ProfileService(_userManager.Object, _env.Object, _imageService.Object, NullLogger<ProfileService>.Instance);
    }

    [Fact]
    public async Task GetProfileAsync_ReturnsDto_WhenUserFound()
    {
        var user = new ApplicationUser
        {
            Id = "1", Email = "jane@example.com",
            FirstName = "Jane", LastName = "Doe", IsActive = true
        };
        _userManager.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        _userManager.Setup(m => m.GetRolesAsync(user)).ReturnsAsync(["Admin"]);

        var result = await _sut.GetProfileAsync("1");

        result.Success.Should().BeTrue();
        result.Data!.Email.Should().Be("jane@example.com");
        result.Data.FullName.Should().Be("Jane Doe");
        result.Data.Roles.Should().ContainSingle(r => r == "Admin");
    }

    [Fact]
    public async Task GetProfileAsync_ReturnsFail_WhenUserNotFound()
    {
        _userManager.Setup(m => m.FindByIdAsync("missing")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.GetProfileAsync("missing");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("User not found.");
    }

    [Fact]
    public async Task UpdateProfileAsync_UpdatesFields_WhenUserFound()
    {
        var user = new ApplicationUser { Id = "1" };
        _userManager.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        _userManager.Setup(m => m.UpdateAsync(user)).ReturnsAsync(IdentityResult.Success);

        var request = new UpdateProfileRequest
        {
            FirstName = "Jane", LastName = "Doe",
            PhoneNumber = "+1 555 000 0000", Address = "123 Main St",
            ZipCode = "10001", Country = "USA",
            BirthDate = new DateOnly(1990, 6, 15)
        };

        var result = await _sut.UpdateProfileAsync("1", request);

        result.Success.Should().BeTrue();
        user.FirstName.Should().Be("Jane");
        user.LastName.Should().Be("Doe");
        user.PhoneNumber.Should().Be("+1 555 000 0000");
        user.BirthDate.Should().Be(new DateOnly(1990, 6, 15));
    }

    [Fact]
    public async Task UpdateProfileAsync_ReturnsFail_WhenUserNotFound()
    {
        _userManager.Setup(m => m.FindByIdAsync("missing")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.UpdateProfileAsync("missing", new UpdateProfileRequest { FirstName = "J", LastName = "D" });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("User not found.");
    }

    [Fact]
    public async Task UpdateProfileAsync_ReturnsFail_WhenIdentityFails()
    {
        var user = new ApplicationUser { Id = "1" };
        _userManager.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        var error = new IdentityError { Code = "Error", Description = "Update failed." };
        _userManager.Setup(m => m.UpdateAsync(user)).ReturnsAsync(IdentityResult.Failed(error));

        var result = await _sut.UpdateProfileAsync("1", new UpdateProfileRequest { FirstName = "J", LastName = "D" });

        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e == "Update failed.");
    }

    [Fact]
    public async Task ChangePasswordAsync_ReturnsOk_WhenSuccess()
    {
        var user = new ApplicationUser { Id = "1" };
        _userManager.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        _userManager.Setup(m => m.ChangePasswordAsync(user, "OldPass1", "NewPass1A"))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _sut.ChangePasswordAsync("1", new ChangePasswordRequest
        {
            CurrentPassword = "OldPass1",
            NewPassword = "NewPass1A",
            ConfirmNewPassword = "NewPass1A"
        });

        result.Success.Should().BeTrue();
        result.Message.Should().Be("Password changed.");
    }

    [Fact]
    public async Task ChangePasswordAsync_ReturnsFail_WhenUserNotFound()
    {
        _userManager.Setup(m => m.FindByIdAsync("missing")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.ChangePasswordAsync("missing", new ChangePasswordRequest
        {
            CurrentPassword = "x", NewPassword = "y", ConfirmNewPassword = "y"
        });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("User not found.");
    }

    [Fact]
    public async Task ChangePasswordAsync_ReturnsFail_WhenPasswordIncorrect()
    {
        var user = new ApplicationUser { Id = "1" };
        _userManager.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        var error = new IdentityError { Code = "PasswordMismatch", Description = "Incorrect password." };
        _userManager.Setup(m => m.ChangePasswordAsync(user, "wrong", "NewPass1A"))
            .ReturnsAsync(IdentityResult.Failed(error));

        var result = await _sut.ChangePasswordAsync("1", new ChangePasswordRequest
        {
            CurrentPassword = "wrong",
            NewPassword = "NewPass1A",
            ConfirmNewPassword = "NewPass1A"
        });

        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("Incorrect password."));
    }

    [Fact]
    public async Task UpdateAvatarAsync_ReturnsFail_WhenContentTypeInvalid()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var result = await _sut.UpdateAvatarAsync("1", stream, "photo.gif", "image/gif");

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateAvatarAsync_ReturnsFail_WhenUserNotFound()
    {
        _userManager.Setup(m => m.FindByIdAsync("missing")).ReturnsAsync((ApplicationUser?)null);
        _env.Setup(e => e.WebRootPath).Returns(Path.GetTempPath());

        using var stream = new MemoryStream([1, 2, 3]);
        var result = await _sut.UpdateAvatarAsync("missing", stream, "photo.jpg", "image/jpeg");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("User not found.");
    }

    [Fact]
    public async Task UpdateAvatarAsync_SavesWebPFile_WhenSuccess()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);
        try
        {
            var user = new ApplicationUser { Id = "user123" };
            _userManager.Setup(m => m.FindByIdAsync("user123")).ReturnsAsync(user);
            _userManager.Setup(m => m.UpdateAsync(user)).ReturnsAsync(IdentityResult.Success);
            _env.Setup(e => e.WebRootPath).Returns(tempDir);
            _imageService
                .Setup(s => s.ProcessAvatarAsync(It.IsAny<Stream>()))
                .ReturnsAsync(new MemoryStream([0x52, 0x49, 0x46, 0x46])); // RIFF header (WebP magic)

            using var stream = new MemoryStream([0xFF, 0xD8, 0xFF]);
            var result = await _sut.UpdateAvatarAsync("user123", stream, "photo.jpg", "image/jpeg");

            result.Success.Should().BeTrue();
            result.Data.Should().StartWith("/uploads/avatars/user123.webp?v=");
            File.Exists(Path.Combine(tempDir, "uploads", "avatars", "user123.webp")).Should().BeTrue();
            user.Avatar.Should().StartWith("/uploads/avatars/user123.webp?v=");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task UpdateSettingsAsync_SavesSerializedJson_WhenUserFound()
    {
        var user = new ApplicationUser { Id = "1" };
        _userManager.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        _userManager.Setup(m => m.UpdateAsync(user)).ReturnsAsync(IdentityResult.Success);

        var request = new UpdateSettingsRequest
        {
            Theme = ThemePreference.Teal,
            IsDarkMode = true,
            SnackbarPosition = SnackbarPosition.BottomLeft
        };

        var result = await _sut.UpdateSettingsAsync("1", request);

        result.Success.Should().BeTrue();
        result.Message.Should().Be("Settings updated.");
        user.UserSettings.Should().NotBeNull();
        user.UserSettings.Should().Contain("\"Teal\"");
        var saved = UserSettingsSerializer.Deserialize(user.UserSettings);
        saved.Theme.Should().Be(ThemePreference.Teal);
        saved.IsDarkMode.Should().BeTrue();
        saved.SnackbarPosition.Should().Be(SnackbarPosition.BottomLeft);
    }

    [Fact]
    public async Task UpdateSettingsAsync_ReturnsFail_WhenUserNotFound()
    {
        _userManager.Setup(m => m.FindByIdAsync("missing")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.UpdateSettingsAsync("missing", new UpdateSettingsRequest());

        result.Success.Should().BeFalse();
        result.Message.Should().Be("User not found.");
    }

    [Fact]
    public async Task UpdateSettingsAsync_ReturnsFail_WhenIdentityFails()
    {
        var user = new ApplicationUser { Id = "1" };
        _userManager.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        var error = new IdentityError { Code = "Error", Description = "Update failed." };
        _userManager.Setup(m => m.UpdateAsync(user)).ReturnsAsync(IdentityResult.Failed(error));

        var result = await _sut.UpdateSettingsAsync("1", new UpdateSettingsRequest());

        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e == "Update failed.");
    }
}
