using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Validators;

public class ItemCategoryRequestValidatorTests
{
    private readonly CreateItemCategoryRequestValidator _create;
    private readonly UpdateItemCategoryRequestValidator _update;

    public ItemCategoryRequestValidatorTests()
    {
        var localizer = new Mock<IStringLocalizer<SharedResource>>();
        localizer.Setup(l => l[It.IsAny<string>()])
                 .Returns((string key) => new LocalizedString(key, key));
        _create = new CreateItemCategoryRequestValidator(localizer.Object);
        _update = new UpdateItemCategoryRequestValidator(localizer.Object);
    }

    // --- CreateItemCategoryRequest ---

    [Fact]
    public void Create_Should_Pass_When_ImageUrl_IsNull()
    {
        var req = new CreateItemCategoryRequest { Name = "X", ImageUrl = null };
        _create.TestValidate(req).ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Create_Should_Pass_When_ImageUrl_IsEmpty()
    {
        var req = new CreateItemCategoryRequest { Name = "X", ImageUrl = "" };
        _create.TestValidate(req).ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Create_Should_Pass_When_ImageUrl_IsHttps()
    {
        var req = new CreateItemCategoryRequest { Name = "X", ImageUrl = "https://example.com/img.png" };
        _create.TestValidate(req).ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Create_Should_Pass_When_ImageUrl_IsServerRelativePath()
    {
        var req = new CreateItemCategoryRequest { Name = "X", ImageUrl = "/uploads/ItemCategories/abc.jpg" };
        _create.TestValidate(req).ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Create_Should_Fail_When_ImageUrl_IsPlainString()
    {
        var req = new CreateItemCategoryRequest { Name = "X", ImageUrl = "not-a-url" };
        _create.TestValidate(req).ShouldHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Create_Should_Fail_When_ImageUrl_HasUnsupportedScheme()
    {
        var req = new CreateItemCategoryRequest { Name = "X", ImageUrl = "ftp://example.com/img.png" };
        _create.TestValidate(req).ShouldHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Create_Should_Fail_When_Name_IsEmpty()
    {
        var req = new CreateItemCategoryRequest { Name = "" };
        _create.TestValidate(req).ShouldHaveValidationErrorFor(x => x.Name);
    }

    // --- UpdateItemCategoryRequest ---

    [Fact]
    public void Update_Should_Pass_When_ImageUrl_IsServerRelativePath()
    {
        var req = new UpdateItemCategoryRequest { Id = 1, Name = "X", ImageUrl = "/uploads/ItemCategories/abc.jpg" };
        _update.TestValidate(req).ShouldNotHaveValidationErrorFor(x => x.ImageUrl);
    }

    [Fact]
    public void Update_Should_Fail_When_ImageUrl_HasUnsupportedScheme()
    {
        var req = new UpdateItemCategoryRequest { Id = 1, Name = "X", ImageUrl = "ftp://bad-scheme.com" };
        _update.TestValidate(req).ShouldHaveValidationErrorFor(x => x.ImageUrl);
    }
}
