using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Validators;

public class CountryRequestValidatorTests
{
    private readonly Mock<ICountryService> _countryService;
    private readonly CreateCountryRequestValidator _create;
    private readonly UpdateCountryRequestValidator _update;

    public CountryRequestValidatorTests()
    {
        var localizer = new Mock<IStringLocalizer<SharedResource>>();
        localizer.Setup(l => l[It.IsAny<string>()])
                 .Returns((string key) => new LocalizedString(key, key));

        _countryService = new Mock<ICountryService>();
        _countryService
            .Setup(s => s.Iso2ExistsAsync(It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _countryService
            .Setup(s => s.Iso3ExistsAsync(It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _create = new CreateCountryRequestValidator(localizer.Object, _countryService.Object);
        _update = new UpdateCountryRequestValidator(localizer.Object, _countryService.Object);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateCountryRequest { ISO2 = "AR", ISO3 = "ARG", ISONumeric = "032" });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ISO2_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateCountryRequest { Name = "Argentina", ISO3 = "ARG", ISONumeric = "032" });
        result.ShouldHaveValidationErrorFor(x => x.ISO2);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ISO2_Exceeds2Chars()
    {
        var result = await _create.TestValidateAsync(new CreateCountryRequest { Name = "Argentina", ISO2 = "ARG", ISO3 = "ARG", ISONumeric = "032" });
        result.ShouldHaveValidationErrorFor(x => x.ISO2);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ISO3_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateCountryRequest { Name = "Argentina", ISO2 = "AR", ISONumeric = "032" });
        result.ShouldHaveValidationErrorFor(x => x.ISO3);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ISO3_Exceeds3Chars()
    {
        var result = await _create.TestValidateAsync(new CreateCountryRequest { Name = "Argentina", ISO2 = "AR", ISO3 = "ARGX", ISONumeric = "032" });
        result.ShouldHaveValidationErrorFor(x => x.ISO3);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ISONumeric_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateCountryRequest { Name = "Argentina", ISO2 = "AR", ISO3 = "ARG" });
        result.ShouldHaveValidationErrorFor(x => x.ISONumeric);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ISO2_AlreadyExists()
    {
        _countryService
            .Setup(s => s.Iso2ExistsAsync("AR", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _create.TestValidateAsync(new CreateCountryRequest { Name = "Argentina", ISO2 = "AR", ISO3 = "ARG", ISONumeric = "032" });
        result.ShouldHaveValidationErrorFor(x => x.ISO2);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ISO3_AlreadyExists()
    {
        _countryService
            .Setup(s => s.Iso3ExistsAsync("ARG", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _create.TestValidateAsync(new CreateCountryRequest { Name = "Argentina", ISO2 = "AR", ISO3 = "ARG", ISONumeric = "032" });
        result.ShouldHaveValidationErrorFor(x => x.ISO3);
    }

    [Fact]
    public async Task Create_Should_Fail_When_PhonePrefix_Exceeds10Chars()
    {
        var result = await _create.TestValidateAsync(new CreateCountryRequest { Name = "Argentina", ISO2 = "AR", ISO3 = "ARG", ISONumeric = "032", PhonePrefix = "+541234567890" });
        result.ShouldHaveValidationErrorFor(x => x.PhonePrefix);
    }

    [Fact]
    public async Task Create_Should_Pass_With_ValidData()
    {
        var result = await _create.TestValidateAsync(new CreateCountryRequest { Name = "Argentina", ISO2 = "AR", ISO3 = "ARG", ISONumeric = "032", PhonePrefix = "+54" });
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_Should_Fail_When_Id_IsZero()
    {
        var result = await _update.TestValidateAsync(new UpdateCountryRequest { Id = 0, Name = "Argentina", ISO2 = "AR", ISO3 = "ARG", ISONumeric = "032" });
        result.ShouldHaveValidationErrorFor(x => x.Id);
    }

    [Fact]
    public async Task Update_Should_Pass_When_ISO2BelongsToSelf()
    {
        _countryService
            .Setup(s => s.Iso2ExistsAsync("AR", 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _update.TestValidateAsync(new UpdateCountryRequest { Id = 1, Name = "Argentina", ISO2 = "AR", ISO3 = "ARG", ISONumeric = "032" });
        result.ShouldNotHaveAnyValidationErrors();
    }
}
