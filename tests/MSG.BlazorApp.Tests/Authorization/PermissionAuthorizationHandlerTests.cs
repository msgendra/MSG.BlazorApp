using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Infrastructure.Authorization;

namespace MSG.BlazorApp.Tests.Authorization;

public class PermissionAuthorizationHandlerTests
{
    private readonly PermissionAuthorizationHandler _handler = new();

    private static AuthorizationHandlerContext CreateContext(
        string permission, params (string type, string value)[] claims)
    {
        var claimsList = claims.Select(c => new Claim(c.type, c.value)).ToList();
        var identity = new ClaimsIdentity(claimsList, "Test");
        var principal = new ClaimsPrincipal(identity);
        var requirement = new PermissionRequirement(permission);
        return new AuthorizationHandlerContext([requirement], principal, null);
    }

    [Fact]
    public async Task HandleRequirementAsync_Succeeds_WhenMatchingPermissionClaimPresent()
    {
        var ctx = CreateContext(
            AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.View),
            ("Permission", "ItemCategories.View"));

        await _handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task HandleRequirementAsync_Fails_WhenNoPermissionClaims()
    {
        var ctx = CreateContext(
            AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Delete));

        await _handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task HandleRequirementAsync_Fails_WhenDifferentPermissionPresent()
    {
        var ctx = CreateContext(
            AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Delete),
            ("Permission", "ItemCategories.View"));

        await _handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task HandleRequirementAsync_Succeeds_WhenMultipleClaimsAndOneMatches()
    {
        var ctx = CreateContext(
            AppFeatures.Permission(AppFeatures.Users, AppFeatures.Actions.Edit),
            ("Permission", "ItemCategories.View"),
            ("Permission", "Users.Edit"),
            ("Permission", "Users.View"));

        await _handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeTrue();
    }
}
