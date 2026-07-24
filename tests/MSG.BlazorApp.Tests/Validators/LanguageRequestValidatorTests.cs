using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Validators;

public class LanguageRequestValidatorTests
{
    private readonly Mock<ILanguageService> _languageService;
    private readonly CreateLanguageRequestValidator _create;
    private readonly UpdateLanguageRequestValidator _update;

    public LanguageRequestValidatorTests()
    {
        var localizer = new Mock<IStringLocalizer<SharedResource>>();
        localizer.Setup(l => l[It.IsAny<string>()])
                 .Returns((string key) => new LocalizedString(key, key));

        _languageService = new Mock<ILanguageService>();
        _languageService
            .Setup(s => s.NameExistsAsync(It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _languageService
            .Setup(s => s.CodeExistsAsync(It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _create = new CreateLanguageRequestValidator(localizer.Object, _languageService.Object);
        _update = new UpdateLanguageRequestValidator(localizer.Object, _languageService.Object);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateLanguageRequest { Code = "en" });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Code_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateLanguageRequest { Name = "English" });
        result.ShouldHaveValidationErrorFor(x => x.Code);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Code_Exceeds10Chars()
    {
        var result = await _create.TestValidateAsync(new CreateLanguageRequest { Name = "English", Code = "en-us-extra" });
        result.ShouldHaveValidationErrorFor(x => x.Code);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_AlreadyExists()
    {
        _languageService
            .Setup(s => s.NameExistsAsync("English", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _create.TestValidateAsync(new CreateLanguageRequest { Name = "English", Code = "en" });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Code_AlreadyExists()
    {
        _languageService
            .Setup(s => s.CodeExistsAsync("en", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _create.TestValidateAsync(new CreateLanguageRequest { Name = "English", Code = "en" });
        result.ShouldHaveValidationErrorFor(x => x.Code);
    }

    [Fact]
    public async Task Create_Should_Pass_With_ValidData()
    {
        var result = await _create.TestValidateAsync(new CreateLanguageRequest { Name = "English", Code = "en" });
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_Should_Pass_When_NameAndCodeBelongToSelf()
    {
        _languageService
            .Setup(s => s.NameExistsAsync("English", 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _languageService
            .Setup(s => s.CodeExistsAsync("en", 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _update.TestValidateAsync(new UpdateLanguageRequest { Id = 1, Name = "English", Code = "en" });
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_Should_Fail_When_Name_AlreadyExists()
    {
        _languageService
            .Setup(s => s.NameExistsAsync("English", 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _update.TestValidateAsync(new UpdateLanguageRequest { Id = 1, Name = "English", Code = "en" });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Update_TreatsZeroId_AsCreateMode_ForUniquenessCheck()
    {
        var result = await _update.TestValidateAsync(new UpdateLanguageRequest { Id = 0, Name = "English", Code = "en" });
        result.ShouldNotHaveAnyValidationErrors();

        _languageService.Verify(s => s.NameExistsAsync("English", null, It.IsAny<CancellationToken>()), Times.Once);
        _languageService.Verify(s => s.CodeExistsAsync("en", null, It.IsAny<CancellationToken>()), Times.Once);
    }
}
