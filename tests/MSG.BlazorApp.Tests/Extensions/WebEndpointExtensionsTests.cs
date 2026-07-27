using FluentAssertions;
using MSG.BlazorApp.Web.Extensions;

namespace MSG.BlazorApp.Tests.Extensions;

public class WebEndpointExtensionsTests
{
    [Theory]
    [InlineData("/dashboard")]
    [InlineData("/posts/some-slug")]
    [InlineData("/")]
    public void IsSafeLocalReturnUrl_LocalPath_ReturnsTrue(string returnUrl)
    {
        WebEndpointExtensions.IsSafeLocalReturnUrl(returnUrl).Should().BeTrue();
    }

    [Theory]
    [InlineData("//evil.com")]
    [InlineData("//evil.com/phish")]
    [InlineData("/\\evil.com")]
    [InlineData("https://evil.com")]
    [InlineData("evil.com")]
    [InlineData(null)]
    [InlineData("")]
    public void IsSafeLocalReturnUrl_OffSiteOrInvalid_ReturnsFalse(string? returnUrl)
    {
        WebEndpointExtensions.IsSafeLocalReturnUrl(returnUrl).Should().BeFalse();
    }
}
