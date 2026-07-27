using FluentAssertions;
using MSG.BlazorApp.Infrastructure.Features.Posts;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostContentSanitizerTests
{
    [Fact]
    public void Sanitize_RemovesScriptTag()
    {
        var result = PostContentSanitizer.Sanitize("<p>Hi</p><script>alert('xss')</script>");

        result.Should().NotContain("<script");
        result.Should().Contain("<p>Hi</p>");
    }

    [Fact]
    public void Sanitize_RemovesOnErrorEventHandler()
    {
        var result = PostContentSanitizer.Sanitize("<img src=\"x\" onerror=\"alert(1)\">");

        result.Should().NotContain("onerror");
    }

    [Fact]
    public void Sanitize_RemovesJavascriptUriFromLink()
    {
        var result = PostContentSanitizer.Sanitize("<a href=\"javascript:alert(1)\">click</a>");

        result.Should().NotContain("javascript:");
    }

    [Fact]
    public void Sanitize_KeepsSafeFormattingTags()
    {
        var result = PostContentSanitizer.Sanitize("<p><strong>Bold</strong> and <em>italic</em></p>");

        result.Should().Contain("<strong>Bold</strong>").And.Contain("<em>italic</em>");
    }

    [Fact]
    public void Sanitize_NullOrEmpty_ReturnsEmptyString()
    {
        PostContentSanitizer.Sanitize(null).Should().BeEmpty();
        PostContentSanitizer.Sanitize(string.Empty).Should().BeEmpty();
    }
}
