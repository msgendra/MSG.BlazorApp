using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage(x => localizer["Validation.PasswordNeedsUppercase"])
            .Matches("[0-9]").WithMessage(x => localizer["Validation.PasswordNeedsDigit"]);
        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.NewPassword).WithMessage(x => localizer["Validation.PasswordsMustMatch"]);
    }
}
