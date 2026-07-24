using FluentAssertions;
using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostRequestValidatorTests
{
    private readonly Mock<IPostService> _postService = new();
    private readonly Mock<IStringLocalizer<SharedResource>> _localizer = new();

    public PostRequestValidatorTests()
    {
        _localizer.Setup(l => l[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));
        _postService.Setup(s => s.SeoUrlExistsAsync(It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
    }

    private CreatePostRequestValidator CreateSut() => new(_localizer.Object, _postService.Object);
    private UpdatePostRequestValidator CreateUpdateSut() => new(_localizer.Object, _postService.Object);

    private static CreatePostRequest ValidCreateRequest() => new()
    {
        Title = "My Post",
        SeoUrl = "my-post",
        ShortDescription = "Summary",
        Author = "Ana",
        Language = "es"
    };

    [Fact]
    public async Task Create_Fails_WhenTitleEmpty()
    {
        var request = ValidCreateRequest();
        request.Title = string.Empty;

        var result = await CreateSut().TestValidateAsync(request);

        result.ShouldHaveValidationErrorFor(x => x.Title);
    }

    [Fact]
    public async Task Create_Fails_WhenSeoUrlEmpty()
    {
        var request = ValidCreateRequest();
        request.SeoUrl = string.Empty;

        var result = await CreateSut().TestValidateAsync(request);

        result.ShouldHaveValidationErrorFor(x => x.SeoUrl);
    }

    [Fact]
    public async Task Create_Fails_WhenSeoUrlAlreadyExists()
    {
        _postService.Setup(s => s.SeoUrlExistsAsync("my-post", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await CreateSut().TestValidateAsync(ValidCreateRequest());

        result.ShouldHaveValidationErrorFor(x => x.SeoUrl);
    }

    [Fact]
    public async Task Create_Fails_WhenValidToBeforeValidFrom()
    {
        var request = ValidCreateRequest();
        request.ValidFrom = new DateTime(2026, 1, 10);
        request.ValidTo = new DateTime(2026, 1, 1);

        var result = await CreateSut().TestValidateAsync(request);

        result.ShouldHaveValidationErrorFor(x => x.ValidTo);
    }

    [Fact]
    public async Task Create_Succeeds_WhenValid()
    {
        var result = await CreateSut().TestValidateAsync(ValidCreateRequest());

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_Fails_WhenSeoUrlAlreadyExistsOnAnotherPost()
    {
        var id = Guid.NewGuid();
        _postService.Setup(s => s.SeoUrlExistsAsync("my-post", id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var request = new UpdatePostRequest
        {
            Id = id,
            Title = "My Post",
            SeoUrl = "my-post",
            Author = "Ana",
            Language = "es"
        };

        var result = await CreateUpdateSut().TestValidateAsync(request);

        result.ShouldHaveValidationErrorFor(x => x.SeoUrl);
    }
}
