using FluentValidation;
using MSG.BlazorApp.Contracts.Items;

namespace MSG.BlazorApp.Application.Validators;

public class AddItemMultimediaRequestValidator : AbstractValidator<AddItemMultimediaRequest>
{
    public AddItemMultimediaRequestValidator()
    {
        RuleFor(x => x.ItemId)
            .GreaterThan(0);

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(1000)
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.FileUrl)
            .NotEmpty();

        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0);
    }
}
