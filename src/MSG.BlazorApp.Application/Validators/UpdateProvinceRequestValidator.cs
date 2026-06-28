using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateProvinceRequestValidator : AbstractValidator<UpdateProvinceRequest>
{
    public UpdateProvinceRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        IProvinceService provinceService)
    {
        RuleFor(x => x.Id)
            .GreaterThan(0);

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.CountryId)
            .NotEqual(0)
            .WithMessage(_ => localizer["Validation.SelectionRequired"]);

        RuleFor(x => x.Name)
            .MustAsync(async (model, name, ct) => !await provinceService.NameExistsAsync(name, model.CountryId, model.Id, ct))
            .WithMessage(_ => localizer["Validation.ProvinceNameAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.Name) && x.CountryId != 0);
    }
}
