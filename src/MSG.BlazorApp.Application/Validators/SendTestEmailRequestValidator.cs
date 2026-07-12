using FluentValidation;
using MSG.BlazorApp.Contracts.Parameters;

namespace MSG.BlazorApp.Application.Validators;

public class SendTestEmailRequestValidator : AbstractValidator<SendTestEmailRequest>
{
    public SendTestEmailRequestValidator()
    {
        RuleFor(x => x.To).NotEmpty().EmailAddress();
    }
}
