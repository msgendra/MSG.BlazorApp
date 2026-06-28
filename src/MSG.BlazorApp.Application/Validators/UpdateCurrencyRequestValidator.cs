using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Currencies;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateCurrencyRequestValidator : AbstractValidator<UpdateCurrencyRequest>
{
    public UpdateCurrencyRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        ICurrencyService currencyService)
    {
        RuleFor(x => x.Id)
            .GreaterThan(0);

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.ISO)
            .NotEmpty()
            .MaximumLength(3);

        RuleFor(x => x.ISO)
            .MustAsync(async (request, iso, ct) => !await currencyService.IsoExistsAsync(iso, request.Id, ct))
            .WithMessage(_ => localizer["Validation.CurrencyISOAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.ISO));
    }
}
