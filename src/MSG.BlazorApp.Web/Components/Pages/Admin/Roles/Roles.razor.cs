using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Roles;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Roles;

public partial class Roles
{
    [Inject] private IRoleService RoleService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private List<RoleDto> _roles = [];
    private string _searchString = string.Empty;
    private bool _loading = true;

    private static readonly HashSet<string> BuiltInRoles = new(StringComparer.OrdinalIgnoreCase) { "ADMIN" };

    private static bool IsBuiltIn(RoleDto role) =>
        BuiltInRoles.Contains(role.Name);

    protected override async Task OnInitializedAsync()
    {
        await LoadRoles();
    }

    private async Task LoadRoles()
    {
        _loading = true;
        var result = await RoleService.GetAllRolesAsync();
        _roles = result.Data ?? [];
        _loading = false;
    }

    private bool FilterFunc(RoleDto role) =>
        string.IsNullOrWhiteSpace(_searchString) ||
        role.Name.Contains(_searchString, StringComparison.OrdinalIgnoreCase) ||
        (role.Description?.Contains(_searchString, StringComparison.OrdinalIgnoreCase) == true);

    private async Task OpenCreateDialog()
    {
        var dialog = await DialogService.ShowAsync<RoleCreateDialog>(L["Roles.CreateTitle"]);
        var result = await dialog.Result;
        if (result is { Canceled: false }) await LoadRoles();
    }

    private async Task OpenEditDialog(RoleDto role)
    {
        var parameters = new DialogParameters<RoleEditDialog> { { x => x.RoleId, role.Id } };
        var dialog = await DialogService.ShowAsync<RoleEditDialog>(L["Roles.EditTitle"], parameters);
        var result = await dialog.Result;
        if (result is { Canceled: false }) await LoadRoles();
    }

    private async Task DeleteRole(RoleDto role)
    {
        if (IsBuiltIn(role)) return;

        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["Roles.DeleteConfirmTitle"],
            string.Format(L["Roles.DeleteConfirmMessage"], role.Name),
            yesText: L["Common.Delete"], cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await RoleService.DeleteRoleAsync(role.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.RoleDeleted"]);
                await LoadRoles();
            }
            else
            {
                Notification.ShowError(L["Roles.DeleteHasUsers"]);
            }
        }
    }
}
