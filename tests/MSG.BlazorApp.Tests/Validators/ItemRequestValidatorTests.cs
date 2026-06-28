using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Items;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Validators;

public class ItemRequestValidatorTests
{
    private readonly Mock<IItemService> _itemService;
    private readonly CreateItemRequestValidator _create;
    private readonly UpdateItemRequestValidator _update;

    public ItemRequestValidatorTests()
    {
        var localizer = new Mock<IStringLocalizer<SharedResource>>();
        localizer.Setup(l => l[It.IsAny<string>()])
                 .Returns((string key) => new LocalizedString(key, key));

        _itemService = new Mock<IItemService>();
        _itemService
            .Setup(s => s.NameExistsAsync(It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _create = new CreateItemRequestValidator(localizer.Object, _itemService.Object);
        _update = new UpdateItemRequestValidator(localizer.Object, _itemService.Object);
    }

    private static CreateItemRequest ValidCreate() => new()
    {
        Name = "Widget",
        CurrencyId = 1,
        CategoryId = 1,
        Price = 9.99m
    };

    private static UpdateItemRequest ValidUpdate(int id = 1) => new()
    {
        Id = id,
        Name = "Widget",
        CurrencyId = 1,
        CategoryId = 1,
        Price = 9.99m
    };

    [Fact]
    public async Task Create_Should_Fail_When_Name_IsEmpty()
    {
        var req = ValidCreate();
        req.Name = string.Empty;
        var result = await _create.TestValidateAsync(req);
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Price_IsZero()
    {
        var req = ValidCreate();
        req.Price = 0;
        var result = await _create.TestValidateAsync(req);
        result.ShouldHaveValidationErrorFor(x => x.Price);
    }

    [Fact]
    public async Task Create_Should_Fail_When_CurrencyId_IsZero()
    {
        var req = ValidCreate();
        req.CurrencyId = 0;
        var result = await _create.TestValidateAsync(req);
        result.ShouldHaveValidationErrorFor(x => x.CurrencyId);
    }

    [Fact]
    public async Task Create_Should_Fail_When_CategoryId_IsZero()
    {
        var req = ValidCreate();
        req.CategoryId = 0;
        var result = await _create.TestValidateAsync(req);
        result.ShouldHaveValidationErrorFor(x => x.CategoryId);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_AlreadyExists()
    {
        _itemService
            .Setup(s => s.NameExistsAsync("Widget", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _create.TestValidateAsync(ValidCreate());
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Pass_With_ValidData()
    {
        var result = await _create.TestValidateAsync(ValidCreate());
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_WhenId_IsZero_ActsLikeCreate_NoSelfExclusion()
    {
        _itemService
            .Setup(s => s.NameExistsAsync("Widget", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _update.TestValidateAsync(ValidUpdate(0));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_Should_Pass_When_NameBelongsToSelf()
    {
        _itemService
            .Setup(s => s.NameExistsAsync("Widget", 5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _update.TestValidateAsync(ValidUpdate(5));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_Should_Fail_When_NameTakenByOther()
    {
        _itemService
            .Setup(s => s.NameExistsAsync("Widget", 5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _update.TestValidateAsync(ValidUpdate(5));
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task AddMultimedia_Should_Fail_When_Name_IsEmpty()
    {
        var validator = new AddItemMultimediaRequestValidator();
        var result = await validator.TestValidateAsync(new AddItemMultimediaRequest
        {
            ItemId = 1,
            Name = string.Empty,
            FileUrl = "/uploads/Items/a.jpg",
            DisplayOrder = 0
        });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task AddMultimedia_Should_Fail_When_FileUrl_IsEmpty()
    {
        var validator = new AddItemMultimediaRequestValidator();
        var result = await validator.TestValidateAsync(new AddItemMultimediaRequest
        {
            ItemId = 1,
            Name = "Photo",
            FileUrl = string.Empty,
            DisplayOrder = 0
        });
        result.ShouldHaveValidationErrorFor(x => x.FileUrl);
    }

    [Fact]
    public async Task AddMultimedia_Should_Pass_With_ValidData()
    {
        var validator = new AddItemMultimediaRequestValidator();
        var result = await validator.TestValidateAsync(new AddItemMultimediaRequest
        {
            ItemId = 1,
            Name = "Photo",
            FileUrl = "/uploads/Items/photo.jpg",
            DisplayOrder = 0
        });
        result.ShouldNotHaveAnyValidationErrors();
    }
}
