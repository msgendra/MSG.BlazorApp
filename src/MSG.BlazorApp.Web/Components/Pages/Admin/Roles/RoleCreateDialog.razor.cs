using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Roles;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Roles;

public partial class RoleCreateDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;

    [Inject] private IRoleService RoleService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly CreateRoleRequest _model = new();
    private bool _saving;

    private async Task HandleCreate()
    {
        _saving = true;
        try
        {
            var result = await RoleService.CreateRoleAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.RoleCreated"]);
                MudDialog.Close(DialogResult.Ok(true));
            }
            else
            {
                Notification.ShowErrors(result.Errors, L["Msg.RoleCreateFailed"]);
            }
        }
        finally
        {
            _saving = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
