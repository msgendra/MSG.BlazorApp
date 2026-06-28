using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Validators;

public class CityRequestValidatorTests
{
    private readonly Mock<ICityService> _cityService;
    private readonly CreateCityRequestValidator _create;
    private readonly UpdateCityRequestValidator _update;

    public CityRequestValidatorTests()
    {
        var localizer = new Mock<IStringLocalizer<SharedResource>>();
        localizer.Setup(l => l[It.IsAny<string>()])
                 .Returns((string key) => new LocalizedString(key, key));

        _cityService = new Mock<ICityService>();
        _cityService
            .Setup(s => s.NameExistsAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _create = new CreateCityRequestValidator(localizer.Object, _cityService.Object);
        _update = new UpdateCityRequestValidator(localizer.Object, _cityService.Object);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateCityRequest { ProvinceId = 1 });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_Exceeds200Chars()
    {
        var result = await _create.TestValidateAsync(new CreateCityRequest { Name = new string('A', 201), ProvinceId = 1 });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Fail_When_ProvinceId_IsZero()
    {
        var result = await _create.TestValidateAsync(new CreateCityRequest { Name = "La Plata" });
        result.ShouldHaveValidationErrorFor(x => x.ProvinceId);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_AlreadyExists_InProvince()
    {
        _cityService
            .Setup(s => s.NameExistsAsync("La Plata", 1, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _create.TestValidateAsync(new CreateCityRequest { Name = "La Plata", ProvinceId = 1 });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Fail_When_PostalCodePattern_Exceeds20Chars()
    {
        var result = await _create.TestValidateAsync(new CreateCityRequest { Name = "La Plata", ProvinceId = 1, PostalCodePattern = new string('A', 21) });
        result.ShouldHaveValidationErrorFor(x => x.PostalCodePattern);
    }

    [Fact]
    public async Task Create_Should_Pass_With_ValidData()
    {
        var result = await _create.TestValidateAsync(new CreateCityRequest { Name = "La Plata", ProvinceId = 1, PostalCodePattern = "B1900" });
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_Should_Fail_When_Id_IsZero()
    {
        var result = await _update.TestValidateAsync(new UpdateCityRequest { Id = 0, Name = "La Plata", ProvinceId = 1 });
        result.ShouldHaveValidationErrorFor(x => x.Id);
    }

    [Fact]
    public async Task Update_Should_Pass_When_NameBelongsToSelf()
    {
        _cityService
            .Setup(s => s.NameExistsAsync("La Plata", 1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _update.TestValidateAsync(new UpdateCityRequest { Id = 1, Name = "La Plata", ProvinceId = 1 });
        result.ShouldNotHaveAnyValidationErrors();
    }
}
