using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class CreateLinkedInPostRequestValidator : AbstractValidator<CreateLinkedInPostRequest>
{
    public CreateLinkedInPostRequestValidator(IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.Commentary)
            .NotEmpty()
            .MaximumLength(3000);

        RuleFor(x => x.ConnectionIds)
            .Must(ids => ids.Count > 0)
            .WithMessage(_ => localizer["Validation.LinkedInSelectAtLeastOneConnection"]);

        RuleFor(x => x.ArticleUrl)
            .Must(url => Uri.TryCreate(url, UriKind.Absolute, out _))
            .WithMessage(_ => localizer["Validation.LinkedInInvalidArticleUrl"])
            .When(x => !string.IsNullOrWhiteSpace(x.ArticleUrl));
    }
}
