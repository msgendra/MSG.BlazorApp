using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage(x => localizer["Validation.PasswordNeedsUppercase"])
            .Matches("[a-z]").WithMessage(x => localizer["Validation.PasswordNeedsLowercase"])
            .Matches("[0-9]").WithMessage(x => localizer["Validation.PasswordNeedsDigit"]);
        RuleFor(x => x.ConfirmNewPassword)
            .NotEmpty()
            .Equal(x => x.NewPassword).WithMessage(x => localizer["Validation.PasswordsMustMatch"]);
    }
}
