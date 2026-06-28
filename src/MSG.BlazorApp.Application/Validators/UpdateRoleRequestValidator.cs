using FluentValidation;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Roles;
using Microsoft.Extensions.Localization;

namespace MSG.BlazorApp.Application.Validators;

public class UpdateRoleRequestValidator : AbstractValidator<UpdateRoleRequest>
{
    public UpdateRoleRequestValidator(IRoleService roleService, IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage(_ => localizer["Validation.NotEmpty"]);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage(_ => localizer["Validation.NotEmpty"])
            .MaximumLength(100).WithMessage(_ => localizer["Validation.MaxLength100"])
            .MustAsync(async (model, name, ct) =>
            {
                var result = await roleService.IsRoleNameTakenAsync(name, model.Id, ct);
                return !result.Data;
            })
            .WithMessage(_ => localizer["Validation.RoleNameAlreadyExists"]);

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage(_ => localizer["Validation.MaxLength500"]);
    }
}
