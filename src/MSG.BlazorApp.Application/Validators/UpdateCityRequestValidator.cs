using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateCityRequestValidator : AbstractValidator<UpdateCityRequest>
{
    public UpdateCityRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        ICityService cityService)
    {
        RuleFor(x => x.Id)
            .GreaterThan(0);

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.ProvinceId)
            .NotEqual(0)
            .WithMessage(_ => localizer["Validation.SelectionRequired"]);

        RuleFor(x => x.Name)
            .MustAsync(async (model, name, ct) => !await cityService.NameExistsAsync(name, model.ProvinceId, model.Id, ct))
            .WithMessage(_ => localizer["Validation.CityNameAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.Name) && x.ProvinceId != 0);

        RuleFor(x => x.PostalCodePattern)
            .MaximumLength(20)
            .When(x => !string.IsNullOrEmpty(x.PostalCodePattern));
    }
}
