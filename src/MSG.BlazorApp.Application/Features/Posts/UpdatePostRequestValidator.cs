using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Application.Features.Posts;

public class UpdatePostRequestValidator : AbstractValidator<UpdatePostRequest>
{
    public UpdatePostRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        IPostService postService)
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(x => x.SeoUrl)
            .NotEmpty()
            .MaximumLength(300)
            .Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$")
            .WithMessage(_ => localizer["Validation.SeoUrlInvalidFormat"]);

        RuleFor(x => x.SeoUrl)
            .MustAsync(async (request, seoUrl, ct) =>
                !await postService.SeoUrlExistsAsync(seoUrl, request.Id, ct))
            .WithMessage(_ => localizer["Validation.PostSeoUrlAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.SeoUrl));

        RuleFor(x => x.ShortDescription)
            .MaximumLength(1000);

        RuleFor(x => x.Author)
            .MaximumLength(200);

        RuleFor(x => x.Language)
            .NotEmpty()
            .MaximumLength(10);

        RuleFor(x => x.ValidTo)
            .GreaterThanOrEqualTo(x => x.ValidFrom!.Value)
            .When(x => x.ValidFrom.HasValue && x.ValidTo.HasValue)
            .WithMessage(_ => localizer["Validation.ValidToBeforeValidFrom"]);
    }
}
