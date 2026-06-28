using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class CreateCountryRequestValidator : AbstractValidator<CreateCountryRequest>
{
    public CreateCountryRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        ICountryService countryService)
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.ISO2)
            .NotEmpty()
            .MaximumLength(2);

        RuleFor(x => x.ISO2)
            .MustAsync(async (iso2, ct) => !await countryService.Iso2ExistsAsync(iso2, ct: ct))
            .WithMessage(_ => localizer["Validation.CountryISO2AlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.ISO2));

        RuleFor(x => x.ISO3)
            .NotEmpty()
            .MaximumLength(3);

        RuleFor(x => x.ISO3)
            .MustAsync(async (iso3, ct) => !await countryService.Iso3ExistsAsync(iso3, ct: ct))
            .WithMessage(_ => localizer["Validation.CountryISO3AlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.ISO3));

        RuleFor(x => x.ISONumeric)
            .NotEmpty()
            .MaximumLength(3);

        RuleFor(x => x.PhonePrefix)
            .MaximumLength(10)
            .When(x => !string.IsNullOrEmpty(x.PhonePrefix));
    }
}
