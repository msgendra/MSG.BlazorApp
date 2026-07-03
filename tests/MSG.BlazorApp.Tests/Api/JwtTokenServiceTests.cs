using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Api.Services;
using MSG.BlazorApp.Api.Settings;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Tests.Api;

public class JwtTokenServiceTests
{
    private static JwtTokenService CreateSut(int expiryMinutes = 60) =>
        new(Options.Create(new JwtSettings
        {
            Issuer = "test-issuer",
            Audience = "test-audience",
            SigningKey = "this-is-a-test-signing-key-with-at-least-32-bytes",
            AccessTokenExpiryMinutes = expiryMinutes
        }));

    [Fact]
    public void GenerateToken_IncludesExpectedClaims()
    {
        var sut = CreateSut();
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };

        var (accessToken, _) = sut.GenerateToken(
            user, new[] { "Admin", "Manager" }, new[] { "ItemCategories.View", "ItemCategories.Add" });

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        jwt.Subject.Should().Be("user-1");
        jwt.Claims.Should().Contain(c => c.Type == ClaimTypes.Email && c.Value == "x@x.com");
        jwt.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value)
            .Should().BeEquivalentTo("Admin", "Manager");
        jwt.Claims.Where(c => c.Type == "Permission").Select(c => c.Value)
            .Should().BeEquivalentTo("ItemCategories.View", "ItemCategories.Add");
        jwt.Issuer.Should().Be("test-issuer");
        jwt.Audiences.Should().Contain("test-audience");
    }

    [Fact]
    public void GenerateToken_RespectsConfiguredExpiry()
    {
        var sut = CreateSut(expiryMinutes: 5);
        var user = new ApplicationUser { Id = "user-1", Email = "x@x.com" };

        var (_, expiresAtUtc) = sut.GenerateToken(user, Array.Empty<string>(), Array.Empty<string>());

        expiresAtUtc.Should().BeCloseTo(DateTime.UtcNow.AddMinutes(5), TimeSpan.FromSeconds(5));
    }
}
