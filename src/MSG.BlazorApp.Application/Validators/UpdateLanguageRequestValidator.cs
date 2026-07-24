using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateLanguageRequestValidator : AbstractValidator<UpdateLanguageRequest>
{
    public UpdateLanguageRequestValidator(
        IStringLocalizer<SharedResource> localizer,
        ILanguageService languageService)
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Code)
            .NotEmpty()
            .MaximumLength(10);

        RuleFor(x => x.Name)
            .MustAsync(async (request, name, ct) =>
                !await languageService.NameExistsAsync(name, request.Id > 0 ? request.Id : (int?)null, ct))
            .WithMessage(_ => localizer["Validation.LanguageNameAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.Name));

        RuleFor(x => x.Code)
            .MustAsync(async (request, code, ct) =>
                !await languageService.CodeExistsAsync(code, request.Id > 0 ? request.Id : (int?)null, ct))
            .WithMessage(_ => localizer["Validation.LanguageCodeAlreadyExists"])
            .When(x => !string.IsNullOrWhiteSpace(x.Code));
    }
}
