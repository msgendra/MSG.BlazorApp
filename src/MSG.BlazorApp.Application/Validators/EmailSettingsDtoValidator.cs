using FluentValidation;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Application.Validators;

public class EmailSettingsDtoValidator : AbstractValidator<EmailSettingsDto>
{
    public EmailSettingsDtoValidator()
    {
        RuleFor(x => x.FromAddress)
            .EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(x.FromAddress));

        RuleFor(x => x.Smtp.Port)
            .InclusiveBetween(1, 65535);

        RuleFor(x => x.Smtp.Host)
            .NotEmpty()
            .When(x => !string.IsNullOrWhiteSpace(x.Smtp.Username) || !string.IsNullOrWhiteSpace(x.Smtp.Password));
    }
}
