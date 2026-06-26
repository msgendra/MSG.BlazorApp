using FluentValidation;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage("First name is required.")
            .MaximumLength(100);

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage("Last name is required.")
            .MaximumLength(100);

        RuleFor(x => x.PhoneNumber)
            .Matches(@"^\+?[0-9\s\-\(\)]{7,20}$")
            .WithMessage("Invalid phone number format.")
            .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));

        RuleFor(x => x.BirthDate)
            .Must(d => d < DateOnly.FromDateTime(DateTime.Today))
            .WithMessage("Birth date must be in the past.")
            .When(x => x.BirthDate.HasValue);

        RuleFor(x => x.Address).MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Address));
        RuleFor(x => x.ZipCode).MaximumLength(20).When(x => !string.IsNullOrWhiteSpace(x.ZipCode));
        RuleFor(x => x.Country).MaximumLength(100).When(x => !string.IsNullOrWhiteSpace(x.Country));
    }
}
