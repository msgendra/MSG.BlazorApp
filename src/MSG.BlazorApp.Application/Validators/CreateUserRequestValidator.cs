using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage(x => localizer["Validation.PasswordNeedsUppercase"])
            .Matches("[0-9]").WithMessage(x => localizer["Validation.PasswordNeedsDigit"]);
        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.Password).WithMessage(x => localizer["Validation.PasswordsMustMatch"]);
        RuleFor(x => x.Role).NotEmpty();
    }
}
