using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateCountryRequestValidator : AbstractValidator<UpdateCountryRequest>
{
    public UpdateCountryRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        ICountryService countryService)
    {
        RuleFor(x => x.Id)
            .GreaterThan(0);

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.ISO2)
            .NotEmpty()
            .MaximumLength(2);

        RuleFor(x => x.ISO2)
            .MustAsync(async (request, iso2, ct) => !await countryService.Iso2ExistsAsync(iso2, request.Id, ct))
            .WithMessage(_ => localizer["Validation.CountryISO2AlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.ISO2));

        RuleFor(x => x.ISO3)
            .NotEmpty()
            .MaximumLength(3);

        RuleFor(x => x.ISO3)
            .MustAsync(async (request, iso3, ct) => !await countryService.Iso3ExistsAsync(iso3, request.Id, ct))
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
