using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PhoneNumber)
            .Matches(@"^\+?[0-9\s\-\(\)]{7,20}$")
            .WithMessage(x => localizer["Validation.InvalidPhoneFormat"])
            .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        RuleFor(x => x.BirthDate)
            .Must(d => d < DateOnly.FromDateTime(DateTime.Today))
            .WithMessage(x => localizer["Validation.BirthDateMustBeInPast"])
            .When(x => x.BirthDate.HasValue);
        RuleFor(x => x.Address).MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Address));
        RuleFor(x => x.ZipCode).MaximumLength(20).When(x => !string.IsNullOrWhiteSpace(x.ZipCode));
        RuleFor(x => x.Country).MaximumLength(100).When(x => !string.IsNullOrWhiteSpace(x.Country));
    }
}
