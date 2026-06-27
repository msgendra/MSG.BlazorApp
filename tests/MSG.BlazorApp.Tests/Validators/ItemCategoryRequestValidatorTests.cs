using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Validators;

public class ItemCategoryRequestValidatorTests
{
    private readonly Mock<IItemCategoryService> _categoryService;
    private readonly CreateItemCategoryRequestValidator _create;
    private readonly UpdateItemCategoryRequestValidator _update;

    public ItemCategoryRequestValidatorTests()
    {
        var localizer = new Mock<IStringLocalizer<SharedResource>>();
        localizer.Setup(l => l[It.IsAny<string>()])
                 .Returns((string key) => new LocalizedString(key, key));

        _categoryService = new Mock<IItemCategoryService>();
        _categoryService
            .Setup(s => s.NameExistsAsync(It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _create = new CreateItemCategoryRequestValidator(localizer.Object, _categoryService.Object);
        _update = new UpdateItemCategoryRequestValidator(localizer.Object, _categoryService.Object);
    }

    // --- ImageUrl rules ---

    [Fact]
    public async Task Create_Should_Pass_When_ImageUrl_IsNull()
    {
        var result = await _create.TestValidateAsync(new CreateItemCategoryRequest { Name = "X", ImageUrl = null });
        result.ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public async Task Create_Should_Pass_When_ImageUrl_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateItemCategoryRequest { Name = "X", ImageUrl = "" });
        result.ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public async Task Create_Should_Pass_When_ImageUrl_IsHttps()
    {
        var result = await _create.TestValidateAsync(new CreateItemCategoryRequest { Name = "X", ImageUrl = "https://example.com/img.png" });
        result.ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public async Task Create_Should_Pass_When_ImageUrl_IsServerRelativePath()
    {
        var result = await _create.TestValidateAsync(new CreateItemCategoryRequest { Name = "X", ImageUrl = "/uploads/ItemCategories/abc.jpg" });
        result.ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ImageUrl_IsPlainString()
    {
        var result = await _create.TestValidateAsync(new CreateItemCategoryRequest { Name = "X", ImageUrl = "not-a-url" });
        result.ShouldHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ImageUrl_HasUnsupportedScheme()
    {
        var result = await _create.TestValidateAsync(new CreateItemCategoryRequest { Name = "X", ImageUrl = "ftp://example.com/img.png" });
        result.ShouldHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateItemCategoryRequest { Name = "" });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    // --- Uniqueness rules ---

    [Fact]
    public async Task Create_Should_Fail_When_Name_AlreadyExists()
    {
        _categoryService
            .Setup(s => s.NameExistsAsync("Drinks", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _create.TestValidateAsync(new CreateItemCategoryRequest { Name = "Drinks" });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Pass_When_Name_IsUnique()
    {
        var result = await _create.TestValidateAsync(new CreateItemCategoryRequest { Name = "NewCategory" });
        result.ShouldNotHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Update_Should_Fail_When_Name_TakenByAnotherCategory()
    {
        _categoryService
            .Setup(s => s.NameExistsAsync("Drinks", 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _update.TestValidateAsync(new UpdateItemCategoryRequest { Id = 2, Name = "Drinks" });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Update_Should_Pass_When_Name_BelongsToSameCategory()
    {
        var result = await _update.TestValidateAsync(new UpdateItemCategoryRequest { Id = 1, Name = "Drinks" });
        result.ShouldNotHaveValidationErrorFor(x => x.Name);
    }

    // --- UpdateItemCategoryRequest ImageUrl rules ---

    [Fact]
    public async Task Update_Should_Pass_When_ImageUrl_IsServerRelativePath()
    {
        var result = await _update.TestValidateAsync(new UpdateItemCategoryRequest { Id = 1, Name = "X", ImageUrl = "/uploads/ItemCategories/abc.jpg" });
        result.ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public async Task Update_Should_Fail_When_ImageUrl_HasUnsupportedScheme()
    {
        var result = await _update.TestValidateAsync(new UpdateItemCategoryRequest { Id = 1, Name = "X", ImageUrl = "ftp://bad-scheme.com" });
        result.ShouldHaveValidationErrorFor(x => x.ImageUrl);
    }
}
