using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Currencies;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Validators;

public class CurrencyRequestValidatorTests
{
    private readonly Mock<ICurrencyService> _currencyService;
    private readonly CreateCurrencyRequestValidator _create;
    private readonly UpdateCurrencyRequestValidator _update;

    public CurrencyRequestValidatorTests()
    {
        var localizer = new Mock<IStringLocalizer<SharedResource>>();
        localizer.Setup(l => l[It.IsAny<string>()])
                 .Returns((string key) => new LocalizedString(key, key));

        _currencyService = new Mock<ICurrencyService>();
        _currencyService
            .Setup(s => s.IsoExistsAsync(It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _create = new CreateCurrencyRequestValidator(localizer.Object, _currencyService.Object);
        _update = new UpdateCurrencyRequestValidator(localizer.Object, _currencyService.Object);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateCurrencyRequest { ISO = "USD" });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ISO_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateCurrencyRequest { Name = "Dollar" });
        result.ShouldHaveValidationErrorFor(x => x.ISO);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ISO_Exceeds3Chars()
    {
        var result = await _create.TestValidateAsync(new CreateCurrencyRequest { Name = "Dollar", ISO = "USDX" });
        result.ShouldHaveValidationErrorFor(x => x.ISO);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ISO_AlreadyExists()
    {
        _currencyService
            .Setup(s => s.IsoExistsAsync("USD", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _create.TestValidateAsync(new CreateCurrencyRequest { Name = "Dollar", ISO = "USD" });
        result.ShouldHaveValidationErrorFor(x => x.ISO);
    }

    [Fact]
    public async Task Create_Should_Pass_With_ValidData()
    {
        var result = await _create.TestValidateAsync(new CreateCurrencyRequest { Name = "Euro", ISO = "EUR" });
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_Should_Fail_When_Id_IsZero()
    {
        var result = await _update.TestValidateAsync(new UpdateCurrencyRequest { Id = 0, Name = "X", ISO = "EUR" });
        result.ShouldHaveValidationErrorFor(x => x.Id);
    }

    [Fact]
    public async Task Update_Should_Pass_When_ISOBelongsToSelf()
    {
        _currencyService
            .Setup(s => s.IsoExistsAsync("EUR", 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _update.TestValidateAsync(new UpdateCurrencyRequest { Id = 1, Name = "Euro", ISO = "EUR" });
        result.ShouldNotHaveAnyValidationErrors();
    }
}
