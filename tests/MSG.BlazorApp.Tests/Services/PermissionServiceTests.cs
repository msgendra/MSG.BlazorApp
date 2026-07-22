using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;

namespace MSG.BlazorApp.Tests.Services;

public class PermissionServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly Mock<ICurrentUserService> _currentUser;
    private readonly PermissionService _sut;

    public PermissionServiceTests()
    {
        _currentUser = new Mock<ICurrentUserService>();
        _currentUser.Setup(s => s.UserId).Returns("test-user-id");
        _currentUser.Setup(s => s.IsAdmin).Returns(true);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, _currentUser.Object);
        _sut = new PermissionService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, NullLogger<PermissionService>.Instance);
    }

    public void Dispose() => _db.Dispose();

    private sealed class TestDbContextFactory(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService currentUser) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options, currentUser);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default)
            => Task.FromResult(CreateDbContext());
    }

    private async Task<ApplicationRole> SeedRoleAsync(string name)
    {
        var role = new ApplicationRole(name) { Id = Guid.NewGuid().ToString() };
        _db.Roles.Add(role);
        await _db.SaveChangesAsync();
        return role;
    }

    // ── GetRolePermissionsAsync ──────────────────────────────────────────────

    [Fact]
    public async Task GetRolePermissionsAsync_ReturnsAllFeaturesWithDefaults_WhenNoRowsExist()
    {
        var role = await SeedRoleAsync("Manager");

        var result = await _sut.GetRolePermissionsAsync(role.Id);

        result.Success.Should().BeTrue();
        result.Data!.Should().HaveCount(AppFeatures.All.Count);
        result.Data.Should().OnlyContain(p =>
            !p.CanView && !p.CanAdd && !p.CanEdit && !p.CanDelete);
    }

    [Fact]
    public async Task GetRolePermissionsAsync_ReturnsStoredValues_WhenRowsExist()
    {
        var role = await SeedRoleAsync("Manager");
        _db.FeaturePermissions.Add(new FeaturePermission
        {
            RoleId = role.Id, Feature = AppFeatures.ItemCategories,
            CanView = true, CanAdd = true, CanEdit = false, CanDelete = false
        });
        await _db.SaveChangesAsync();

        var result = await _sut.GetRolePermissionsAsync(role.Id);

        result.Success.Should().BeTrue();
        var row = result.Data!.Single(p => p.Feature == AppFeatures.ItemCategories);
        row.CanView.Should().BeTrue();
        row.CanAdd.Should().BeTrue();
        row.CanEdit.Should().BeFalse();
        row.CanDelete.Should().BeFalse();
    }

    [Fact]
    public async Task GetRolePermissionsAsync_ReturnsFalseDefaults_ForFeaturesWithNoRow()
    {
        var role = await SeedRoleAsync("User");
        _db.FeaturePermissions.Add(new FeaturePermission
        {
            RoleId = role.Id, Feature = AppFeatures.Users,
            CanView = true, CanAdd = false, CanEdit = false, CanDelete = false
        });
        await _db.SaveChangesAsync();

        var result = await _sut.GetRolePermissionsAsync(role.Id);

        result.Success.Should().BeTrue();
        result.Data!.Should().HaveCount(AppFeatures.All.Count);
        var noRow = result.Data!.Single(p => p.Feature == AppFeatures.ItemCategories);
        noRow.CanView.Should().BeFalse();
    }

    // ── SaveRolePermissionsAsync ─────────────────────────────────────────────

    [Fact]
    public async Task SaveRolePermissionsAsync_InsertsRows_WhenNoneExist()
    {
        var role = await SeedRoleAsync("Manager");
        var request = new SaveRolePermissionsRequest(
            role.Id,
            AppFeatures.All.Select(f => new FeaturePermissionDto(f, true, true, false, false)).ToList());

        var result = await _sut.SaveRolePermissionsAsync(request);

        result.Success.Should().BeTrue();
        var saved = await _db.FeaturePermissions.Where(fp => fp.RoleId == role.Id).ToListAsync();
        saved.Should().HaveCount(AppFeatures.All.Count);
        saved.Should().OnlyContain(fp => fp.CanView && fp.CanAdd && !fp.CanEdit && !fp.CanDelete);
    }

    [Fact]
    public async Task SaveRolePermissionsAsync_ReplacesExistingRows()
    {
        var role = await SeedRoleAsync("User");
        _db.FeaturePermissions.Add(new FeaturePermission
        {
            RoleId = role.Id, Feature = AppFeatures.ItemCategories,
            CanView = true, CanAdd = true, CanEdit = true, CanDelete = true
        });
        await _db.SaveChangesAsync();

        var request = new SaveRolePermissionsRequest(
            role.Id,
            AppFeatures.All.Select(f => new FeaturePermissionDto(f, false, false, false, false)).ToList());

        var result = await _sut.SaveRolePermissionsAsync(request);

        result.Success.Should().BeTrue();
        var saved = await _db.FeaturePermissions
            .Where(fp => fp.RoleId == role.Id && fp.Feature == AppFeatures.ItemCategories)
            .SingleAsync();
        saved.CanView.Should().BeFalse();
    }

    [Fact]
    public async Task SaveRolePermissionsAsync_ReturnsFail_WhenCallerIsNotAdmin()
    {
        _currentUser.Setup(s => s.IsAdmin).Returns(false);
        var role = await SeedRoleAsync("User");
        var request = new SaveRolePermissionsRequest(
            role.Id,
            AppFeatures.All.Select(f => new FeaturePermissionDto(f, true, false, false, false)).ToList());

        var result = await _sut.SaveRolePermissionsAsync(request);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task SaveRolePermissionsAsync_ReturnsFail_WhenFeatureNameIsInvalid()
    {
        var role = await SeedRoleAsync("Manager");
        var request = new SaveRolePermissionsRequest(
            role.Id,
            [new FeaturePermissionDto("NonExistentFeature", true, false, false, false)]);

        var result = await _sut.SaveRolePermissionsAsync(request);

        result.Success.Should().BeFalse();
    }

    // ── GetPermissionClaimValuesAsync ────────────────────────────────────────

    [Fact]
    public async Task GetPermissionClaimValuesAsync_ReturnsEveryPermission_WhenAdminRole()
    {
        var result = await _sut.GetPermissionClaimValuesAsync(new List<string> { "Admin" });

        result.Should().HaveCount(AppFeatures.All.Count * AppFeatures.Actions.All.Count);
        result.Should().Contain(AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Delete));
    }

    [Fact]
    public async Task GetPermissionClaimValuesAsync_ReturnsGrantedPermissionsOnly_ForNonAdminRole()
    {
        var role = await SeedRoleAsync("Manager");
        _db.FeaturePermissions.Add(new FeaturePermission
        {
            RoleId = role.Id, Feature = AppFeatures.ItemCategories,
            CanView = true, CanAdd = true, CanEdit = false, CanDelete = false
        });
        await _db.SaveChangesAsync();

        var result = await _sut.GetPermissionClaimValuesAsync(new List<string> { "Manager" });

        result.Should().BeEquivalentTo(new[]
        {
            AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.View),
            AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Add)
        });
    }

    [Fact]
    public async Task GetPermissionClaimValuesAsync_ReturnsEmpty_WhenRoleHasNoPermissions()
    {
        var role = await SeedRoleAsync("User");

        var result = await _sut.GetPermissionClaimValuesAsync(new List<string> { "User" });

        result.Should().BeEmpty();
    }
}
