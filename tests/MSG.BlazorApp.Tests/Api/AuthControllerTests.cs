using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Moq;
using MSG.BlazorApp.Api.Controllers;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Api;

public class AuthControllerTests
{
    private readonly Mock<IAuthService> _authServiceMock = new();
    private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
    private readonly Mock<IJwtTokenService> _tokenServiceMock = new();
    private readonly Mock<IPermissionService> _permissionServiceMock = new();
    private readonly AuthController _sut;

    public AuthControllerTests()
    {
        _userManagerMock = MockHelpers.CreateUserManager();
        _sut = new AuthController(
            _authServiceMock.Object, _userManagerMock.Object, _tokenServiceMock.Object, _permissionServiceMock.Object);
    }

    [Fact]
    public async Task Login_ReturnsUnauthorized_WhenCredentialsInvalid()
    {
        _authServiceMock.Setup(s => s.ValidateCredentialsAsync(It.IsAny<LoginRequest>()))
            .ReturnsAsync(ServiceResult<string>.Fail("Invalid email or password."));

        var result = await _sut.Login(new LoginRequest { Email = "x@x.com", Password = "wrong" });

        result.Should().BeOfType<UnauthorizedObjectResult>();
    }

    [Fact]
    public async Task Login_ReturnsUnauthorized_WhenUserLookupFails()
    {
        _authServiceMock.Setup(s => s.ValidateCredentialsAsync(It.IsAny<LoginRequest>()))
            .ReturnsAsync(ServiceResult<string>.Ok("user-1"));
        _userManagerMock.Setup(m => m.FindByIdAsync("user-1")).ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.Login(new LoginRequest { Email = "x@x.com", Password = "pass" });

        result.Should().BeOfType<UnauthorizedObjectResult>();
    }

    [Fact]
    public async Task Login_ReturnsToken_WhenCredentialsValid()
    {
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };
        var roles = new List<string> { "Admin" };
        var permissions = new List<string> { "ItemCategories.View" };
        _authServiceMock.Setup(s => s.ValidateCredentialsAsync(It.IsAny<LoginRequest>()))
            .ReturnsAsync(ServiceResult<string>.Ok("user-1"));
        _userManagerMock.Setup(m => m.FindByIdAsync("user-1")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.GetRolesAsync(user)).ReturnsAsync(roles);
        _permissionServiceMock
            .Setup(s => s.GetPermissionClaimValuesAsync(roles, It.IsAny<CancellationToken>()))
            .ReturnsAsync(permissions);
        _tokenServiceMock
            .Setup(t => t.GenerateToken(
                user,
                It.Is<IEnumerable<string>>(r => r.Contains("Admin")),
                It.Is<IEnumerable<string>>(p => p.Contains("ItemCategories.View"))))
            .Returns(("signed-token", DateTime.UtcNow.AddHours(1)));

        var result = await _sut.Login(new LoginRequest { Email = "x@x.com", Password = "pass" });

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var response = okResult.Value.Should().BeOfType<LoginResponse>().Subject;
        response.AccessToken.Should().Be("signed-token");
        _permissionServiceMock.Verify(
            s => s.GetPermissionClaimValuesAsync(roles, It.IsAny<CancellationToken>()), Times.Once);
    }
}
