using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Currencies;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class CreateCurrencyRequestValidator : AbstractValidator<CreateCurrencyRequest>
{
    public CreateCurrencyRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        ICurrencyService currencyService)
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.ISO)
            .NotEmpty()
            .MaximumLength(3);

        RuleFor(x => x.ISO)
            .MustAsync(async (iso, ct) => !await currencyService.IsoExistsAsync(iso, ct: ct))
            .WithMessage(_ => localizer["Validation.CurrencyISOAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.ISO));
    }
}
