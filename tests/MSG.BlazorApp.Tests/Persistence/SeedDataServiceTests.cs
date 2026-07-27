using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Tests.Helpers;

namespace MSG.BlazorApp.Tests.Persistence;

public class SeedDataServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
    private readonly Mock<RoleManager<ApplicationRole>> _roleManagerMock;

    public SeedDataServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);

        _userManagerMock = MockHelpers.CreateUserManager();
        _userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>())).ReturnsAsync((ApplicationUser?)null);
        _userManagerMock.Setup(m => m.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.AddToRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Success);

        _roleManagerMock = MockHelpers.CreateRoleManager();
        _roleManagerMock.Setup(r => r.RoleExistsAsync(It.IsAny<string>())).ReturnsAsync(true);
        _roleManagerMock.Setup(r => r.FindByNameAsync(It.IsAny<string>())).ReturnsAsync((ApplicationRole?)null);
    }

    public void Dispose() => _db.Dispose();

    private SeedDataService CreateSut(IConfiguration configuration, bool isDevelopment)
    {
        var env = new Mock<IHostEnvironment>();
        env.Setup(e => e.EnvironmentName).Returns(isDevelopment ? Environments.Development : Environments.Production);

        return new SeedDataService(
            _userManagerMock.Object,
            _roleManagerMock.Object,
            configuration,
            env.Object,
            NullLogger<SeedDataService>.Instance,
            _db);
    }

    private static IConfiguration BuildConfig(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact]
    public async Task SeedAsync_ProductionWithDefaultPassword_DoesNotCreateAdminUser()
    {
        var sut = CreateSut(BuildConfig(new()), isDevelopment: false);

        await sut.SeedAsync();

        _userManagerMock.Verify(m => m.CreateAsync(
            It.Is<ApplicationUser>(u => u.Email == "admin@msgapp.com"), "Admin@123456"), Times.Never);
    }

    [Fact]
    public async Task SeedAsync_DevelopmentWithDefaultPassword_CreatesAdminUser()
    {
        var sut = CreateSut(BuildConfig(new()), isDevelopment: true);

        await sut.SeedAsync();

        _userManagerMock.Verify(m => m.CreateAsync(
            It.Is<ApplicationUser>(u => u.Email == "admin@msgapp.com"), "Admin@123456"), Times.Once);
    }

    [Fact]
    public async Task SeedAsync_ProductionWithCustomPassword_CreatesAdminUser()
    {
        var sut = CreateSut(BuildConfig(new() { ["Seed:AdminPassword"] = "S0me-R3al-Secret!" }), isDevelopment: false);

        await sut.SeedAsync();

        _userManagerMock.Verify(m => m.CreateAsync(
            It.Is<ApplicationUser>(u => u.Email == "admin@msgapp.com"), "S0me-R3al-Secret!"), Times.Once);
    }
}
