using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Services;
using MSG.BlazorApp.Infrastructure.Settings;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Services;

public class UserServiceTests
{
    private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
    private readonly Mock<IEmailJobService> _emailJobMock = new();
    private readonly Mock<ICurrentUserService> _currentUserServiceMock = new();
    private readonly UserService _sut;

    public UserServiceTests()
    {
        _userManagerMock = MockHelpers.CreateUserManager();
        var emailSettings = Options.Create(new EmailSettings { AppBaseUrl = "https://localhost:5001" });
        _sut = new UserService(
            _userManagerMock.Object,
            _emailJobMock.Object,
            _currentUserServiceMock.Object,
            emailSettings,
            NullLogger<UserService>.Instance);
    }

    [Fact]
    public async Task GetUserByIdAsync_ReturnsFailure_WhenUserNotFound()
    {
        _userManagerMock.Setup(m => m.FindByIdAsync("missing"))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.GetUserByIdAsync("missing");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("User not found.");
    }

    [Fact]
    public async Task GetUserByIdAsync_ReturnsUser_WhenFound()
    {
        var user = new ApplicationUser { Id = "1", Email = "x@x.com", FirstName = "A", LastName = "B", IsActive = true };
        _userManagerMock.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.GetRolesAsync(user)).ReturnsAsync(new List<string> { "Admin" });

        var result = await _sut.GetUserByIdAsync("1");

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.Email.Should().Be("x@x.com");
        result.Data.Roles.Should().Contain("Admin");
    }

    [Fact]
    public async Task CreateUserAsync_ReturnsFailure_WhenEmailExists()
    {
        var existing = new ApplicationUser { Email = "x@x.com" };
        _userManagerMock.Setup(m => m.FindByEmailAsync("x@x.com")).ReturnsAsync(existing);

        var result = await _sut.CreateUserAsync(new CreateUserRequest
        {
            Email = "x@x.com", FirstName = "A", LastName = "B",
            Role = "User"
        });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Email already in use.");
    }

    [Fact]
    public async Task CreateUserAsync_ReturnsSuccess_WhenValid()
    {
        _userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);
        _userManagerMock.Setup(m => m.CreateAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.AddToRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.GeneratePasswordResetTokenAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync("reset-token");

        var result = await _sut.CreateUserAsync(new CreateUserRequest
        {
            Email = "new@x.com", FirstName = "A", LastName = "B",
            Role = "User"
        });

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task CreateUserAsync_EnqueuesWelcomeEmailWithSetPasswordUrl_WhenUserCreated()
    {
        _userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);
        _userManagerMock.Setup(m => m.CreateAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.AddToRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.GeneratePasswordResetTokenAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync("reset-token");

        await _sut.CreateUserAsync(new CreateUserRequest
        {
            Email = "new@x.com", FirstName = "Ana", LastName = "García",
            Role = "User"
        });

        _emailJobMock.Verify(e => e.EnqueueWelcomeEmail(
            "new@x.com",
            "Ana García",
            "es",
            It.Is<string>(url => url.Contains("/reset-password") && url.Contains("reset-token"))),
            Times.Once);
    }

    [Fact]
    public async Task DeleteUserAsync_ReturnsFailure_WhenUserNotFound()
    {
        _userManagerMock.Setup(m => m.FindByIdAsync("x")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.DeleteUserAsync("x");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("User not found.");
    }

    [Fact]
    public async Task DeleteUserAsync_ReturnsSuccess_WhenDeleted()
    {
        var user = new ApplicationUser { Id = "1" };
        _userManagerMock.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.DeleteAsync(user)).ReturnsAsync(IdentityResult.Success);

        var result = await _sut.DeleteUserAsync("1");

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task ToggleActiveAsync_ReturnsFailure_WhenUserNotFound()
    {
        _userManagerMock.Setup(m => m.FindByIdAsync("x")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.ToggleActiveAsync("x");

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task ToggleActiveAsync_TogglesAndReturnsSuccess()
    {
        var user = new ApplicationUser { Id = "1", IsActive = true };
        _userManagerMock.Setup(m => m.FindByIdAsync("1")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.UpdateAsync(user)).ReturnsAsync(IdentityResult.Success);

        var result = await _sut.ToggleActiveAsync("1");

        result.Success.Should().BeTrue();
        user.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateUserAsync_ReturnsFailure_WhenManagerTriesToEditAdmin()
    {
        var targetUser = new ApplicationUser { Id = "target" };
        _currentUserServiceMock.Setup(m => m.UserId).Returns("current");
        _currentUserServiceMock.Setup(m => m.Roles).Returns(new List<string> { "Manager" });
        _userManagerMock.Setup(m => m.FindByIdAsync("target")).ReturnsAsync(targetUser);
        _userManagerMock.Setup(m => m.GetRolesAsync(targetUser)).ReturnsAsync(new List<string> { "Admin" });

        var result = await _sut.UpdateUserAsync(new UpdateUserRequest
        {
            Id = "target", FirstName = "X", LastName = "Y",
            Email = "x@y.com", Role = "User"
        });

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Cannot modify a user with a higher role.");
    }

    [Fact]
    public async Task UpdateUserAsync_ReturnsFailure_WhenUserTriesToEditManager()
    {
        var targetUser = new ApplicationUser { Id = "target" };
        _currentUserServiceMock.Setup(m => m.UserId).Returns("current");
        _currentUserServiceMock.Setup(m => m.Roles).Returns(new List<string> { "User" });
        _userManagerMock.Setup(m => m.FindByIdAsync("target")).ReturnsAsync(targetUser);
        _userManagerMock.Setup(m => m.GetRolesAsync(targetUser)).ReturnsAsync(new List<string> { "Manager" });

        var result = await _sut.UpdateUserAsync(new UpdateUserRequest
        {
            Id = "target", FirstName = "X", LastName = "Y",
            Email = "x@y.com", Role = "User"
        });

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateUserAsync_ReturnsSuccess_WhenAdminEditsManager()
    {
        var targetUser = new ApplicationUser { Id = "target" };
        _currentUserServiceMock.Setup(m => m.UserId).Returns("current");
        _currentUserServiceMock.Setup(m => m.Roles).Returns(new List<string> { "Admin" });
        _userManagerMock.Setup(m => m.FindByIdAsync("target")).ReturnsAsync(targetUser);
        _userManagerMock.Setup(m => m.GetRolesAsync(targetUser)).ReturnsAsync(new List<string> { "Manager" });
        _userManagerMock.Setup(m => m.UpdateAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.RemoveFromRolesAsync(It.IsAny<ApplicationUser>(), It.IsAny<IList<string>>()))
            .ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.AddToRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _sut.UpdateUserAsync(new UpdateUserRequest
        {
            Id = "target", FirstName = "X", LastName = "Y",
            Email = "x@y.com", Role = "User"
        });

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateUserAsync_AllowsUserToEditThemselves_RegardlessOfRole()
    {
        var currentUser = new ApplicationUser { Id = "self" };
        _currentUserServiceMock.Setup(m => m.UserId).Returns("self");
        _userManagerMock.Setup(m => m.FindByIdAsync("self")).ReturnsAsync(currentUser);
        _userManagerMock.Setup(m => m.UpdateAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.RemoveFromRolesAsync(It.IsAny<ApplicationUser>(), It.IsAny<IList<string>>()))
            .ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.AddToRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _sut.UpdateUserAsync(new UpdateUserRequest
        {
            Id = "self", FirstName = "X", LastName = "Y",
            Email = "x@y.com", Role = "User"
        });

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task ToggleActiveAsync_ReturnsFailure_WhenUserTriesToDeactivateAdmin()
    {
        var targetUser = new ApplicationUser { Id = "target" };
        _currentUserServiceMock.Setup(m => m.UserId).Returns("current");
        _currentUserServiceMock.Setup(m => m.Roles).Returns(new List<string> { "User" });
        _userManagerMock.Setup(m => m.FindByIdAsync("target")).ReturnsAsync(targetUser);
        _userManagerMock.Setup(m => m.GetRolesAsync(targetUser)).ReturnsAsync(new List<string> { "Admin" });

        var result = await _sut.ToggleActiveAsync("target");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Cannot modify a user with a higher role.");
    }

    [Fact]
    public async Task ToggleActiveAsync_AllowsUserToDeactivateThemselves_RegardlessOfRole()
    {
        var user = new ApplicationUser { Id = "self", IsActive = true };
        _currentUserServiceMock.Setup(m => m.UserId).Returns("self");
        _userManagerMock.Setup(m => m.FindByIdAsync("self")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.UpdateAsync(user)).ReturnsAsync(IdentityResult.Success);

        var result = await _sut.ToggleActiveAsync("self");

        result.Success.Should().BeTrue();
    }
}
