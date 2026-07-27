using FluentAssertions;
using MSG.BlazorApp.Infrastructure.Common;

namespace MSG.BlazorApp.Tests.Common;

public class UploadFileValidatorTests
{
    private static readonly HashSet<string> ImageExtensions = [".jpg", ".jpeg", ".png", ".webp", ".gif"];

    [Theory]
    [InlineData("photo.jpg")]
    [InlineData("photo.JPG")]
    [InlineData("photo.png")]
    public void IsAllowedExtension_AllowListedExtension_ReturnsTrue(string fileName)
    {
        UploadFileValidator.IsAllowedExtension(fileName, ImageExtensions).Should().BeTrue();
    }

    [Theory]
    [InlineData("payload.html")]
    [InlineData("payload.svg")]
    [InlineData("payload.js")]
    [InlineData("noextension")]
    public void IsAllowedExtension_NotAllowListed_ReturnsFalse(string fileName)
    {
        UploadFileValidator.IsAllowedExtension(fileName, ImageExtensions).Should().BeFalse();
    }
}
