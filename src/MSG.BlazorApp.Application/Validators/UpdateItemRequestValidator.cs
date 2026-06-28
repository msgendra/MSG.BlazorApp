using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Items;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateItemRequestValidator : AbstractValidator<UpdateItemRequest>
{
    public UpdateItemRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        IItemService itemService)
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Name)
            .MustAsync(async (request, name, ct) =>
                !await itemService.NameExistsAsync(name, request.Id > 0 ? request.Id : (int?)null, ct))
            .WithMessage(_ => localizer["Validation.ItemNameAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.Name));

        RuleFor(x => x.Description)
            .MaximumLength(2000)
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.CurrencyId)
            .NotEqual(0)
            .WithMessage(_ => localizer["Validation.SelectionRequired"]);

        RuleFor(x => x.CategoryId)
            .NotEqual(0)
            .WithMessage(_ => localizer["Validation.SelectionRequired"]);

        RuleFor(x => x.Price)
            .GreaterThan(0);
    }
}
