using FluentAssertions;
using Microsoft.AspNetCore.Http;
using MSG.BlazorApp.Infrastructure.Services;
using System.Security.Claims;

namespace MSG.BlazorApp.Tests.Services;

public class HangfireDashboardAuthFilterTests
{
    [Fact]
    public void AuthorizeHttpContext_WhenUnauthenticated_ReturnsFalse()
    {
        var httpContext = new DefaultHttpContext();

        var result = HangfireDashboardAuthFilter.AuthorizeHttpContext(httpContext);

        result.Should().BeFalse();
    }

    [Fact]
    public void AuthorizeHttpContext_WhenAuthenticatedButNotAdmin_ReturnsFalse()
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.Name, "user@test.com") },
                authenticationType: "Test"))
        };

        var result = HangfireDashboardAuthFilter.AuthorizeHttpContext(httpContext);

        result.Should().BeFalse();
    }

    [Fact]
    public void AuthorizeHttpContext_WhenAuthenticatedAdmin_ReturnsTrue()
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.Name, "admin@test.com"),
                    new Claim(ClaimTypes.Role, "Admin")
                },
                authenticationType: "Test"))
        };

        var result = HangfireDashboardAuthFilter.AuthorizeHttpContext(httpContext);

        result.Should().BeTrue();
    }
}
