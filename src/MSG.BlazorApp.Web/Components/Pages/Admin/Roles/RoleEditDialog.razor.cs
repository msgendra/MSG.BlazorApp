using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Roles;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Roles;

public partial class RoleEditDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
    [Parameter] public string RoleId { get; set; } = string.Empty;

    [Inject] private IRoleService RoleService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly UpdateRoleRequest _model = new();
    private bool _loading = true;
    private bool _loadError;
    private bool _saving;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var result = await RoleService.GetRoleByIdAsync(RoleId);
            if (result.Success && result.Data is not null)
            {
                var role = result.Data;
                _model.Id = role.Id;
                _model.Name = role.Name;
                _model.Description = role.Description;
            }
            else
            {
                _loadError = true;
            }
        }
        catch
        {
            _loadError = true;
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task HandleUpdate()
    {
        _saving = true;
        try
        {
            var result = await RoleService.UpdateRoleAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.RoleUpdated"]);
                MudDialog.Close(DialogResult.Ok(true));
            }
            else
            {
                Notification.ShowError(L["Msg.RoleUpdateFailed"]);
            }
        }
        finally
        {
            _saving = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
