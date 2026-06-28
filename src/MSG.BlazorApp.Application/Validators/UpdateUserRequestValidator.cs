using FluentValidation;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Authorization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator(
        ICurrentUserService currentUserService,
        IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Role).NotEmpty();

        RuleFor(x => x)
            .Must(request =>
            {
                var currentLevel = UserRoleLevel.GetLevel(currentUserService.Roles);
                var targetLevel = UserRoleLevel.GetLevel([request.TargetUserCurrentRole]);
                return currentLevel >= targetLevel;
            })
            .WithMessage(_ => localizer["Validation.CannotModifyHigherRole"])
            .When(x => !string.IsNullOrEmpty(x.TargetUserCurrentRole));
    }
}
