using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Application.Validators;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Tests.Validators;

public class ProvinceRequestValidatorTests
{
    private readonly Mock<IProvinceService> _provinceService;
    private readonly CreateProvinceRequestValidator _create;
    private readonly UpdateProvinceRequestValidator _update;

    public ProvinceRequestValidatorTests()
    {
        var localizer = new Mock<IStringLocalizer<SharedResource>>();
        localizer.Setup(l => l[It.IsAny<string>()])
                 .Returns((string key) => new LocalizedString(key, key));

        _provinceService = new Mock<IProvinceService>();
        _provinceService
            .Setup(s => s.NameExistsAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _create = new CreateProvinceRequestValidator(localizer.Object, _provinceService.Object);
        _update = new UpdateProvinceRequestValidator(localizer.Object, _provinceService.Object);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_IsEmpty()
    {
        var result = await _create.TestValidateAsync(new CreateProvinceRequest { CountryId = 1 });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_Exceeds200Chars()
    {
        var result = await _create.TestValidateAsync(new CreateProvinceRequest { Name = new string('A', 201), CountryId = 1 });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Fail_When_CountryId_IsZero()
    {
        var result = await _create.TestValidateAsync(new CreateProvinceRequest { Name = "Buenos Aires" });
        result.ShouldHaveValidationErrorFor(x => x.CountryId);
    }

    [Fact]
    public async Task Create_Should_Fail_When_Name_AlreadyExists_InCountry()
    {
        _provinceService
            .Setup(s => s.NameExistsAsync("Buenos Aires", 1, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _create.TestValidateAsync(new CreateProvinceRequest { Name = "Buenos Aires", CountryId = 1 });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task Create_Should_Pass_With_ValidData()
    {
        var result = await _create.TestValidateAsync(new CreateProvinceRequest { Name = "Buenos Aires", CountryId = 1 });
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Update_Should_Fail_When_Id_IsZero()
    {
        var result = await _update.TestValidateAsync(new UpdateProvinceRequest { Id = 0, Name = "Buenos Aires", CountryId = 1 });
        result.ShouldHaveValidationErrorFor(x => x.Id);
    }

    [Fact]
    public async Task Update_Should_Pass_When_NameBelongsToSelf()
    {
        _provinceService
            .Setup(s => s.NameExistsAsync("Buenos Aires", 1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _update.TestValidateAsync(new UpdateProvinceRequest { Id = 1, Name = "Buenos Aires", CountryId = 1 });
        result.ShouldNotHaveAnyValidationErrors();
    }
}
