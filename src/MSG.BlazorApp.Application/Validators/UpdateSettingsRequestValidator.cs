using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateSettingsRequestValidator : AbstractValidator<UpdateSettingsRequest>
{
    public UpdateSettingsRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.CultureCode)
            .Must(c => SupportedCultures.All.Contains(c))
            .WithMessage(x => localizer["Validation.InvalidCulture"]);
    }
}
