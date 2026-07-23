using FluentAssertions;
using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Validators;

public class CreateLinkedInPostRequestValidatorTests
{
    private readonly CreateLinkedInPostRequestValidator _sut;

    public CreateLinkedInPostRequestValidatorTests()
    {
        var localizer = new Mock<IStringLocalizer<SharedResource>>();
        localizer.Setup(l => l[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));

        _sut = new CreateLinkedInPostRequestValidator(localizer.Object);
    }

    [Fact]
    public void Commentary_Required()
    {
        var request = new CreateLinkedInPostRequest { Commentary = "", ConnectionIds = [1] };
        var result = _sut.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Commentary);
    }

    [Fact]
    public void Commentary_RejectsOver3000Characters()
    {
        var request = new CreateLinkedInPostRequest { Commentary = new string('a', 3001), ConnectionIds = [1] };
        var result = _sut.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Commentary);
    }

    [Fact]
    public void ConnectionIds_RequiresAtLeastOne()
    {
        var request = new CreateLinkedInPostRequest { Commentary = "Hello", ConnectionIds = [] };
        var result = _sut.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.ConnectionIds);
    }

    [Fact]
    public void ArticleUrl_RejectsInvalidUrl()
    {
        var request = new CreateLinkedInPostRequest { Commentary = "Hello", ConnectionIds = [1], ArticleUrl = "not-a-url" };
        var result = _sut.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.ArticleUrl);
    }

    [Fact]
    public void ArticleUrl_AllowsNull()
    {
        var request = new CreateLinkedInPostRequest { Commentary = "Hello", ConnectionIds = [1], ArticleUrl = null };
        var result = _sut.TestValidate(request);
        result.ShouldNotHaveValidationErrorFor(x => x.ArticleUrl);
    }

    [Fact]
    public void ValidRequest_HasNoErrors()
    {
        var request = new CreateLinkedInPostRequest
        {
            Commentary = "Hello LinkedIn",
            ConnectionIds = [1, 2],
            ArticleUrl = "https://example.com/article"
        };
        var result = _sut.TestValidate(request);
        result.ShouldNotHaveAnyValidationErrors();
    }
}
