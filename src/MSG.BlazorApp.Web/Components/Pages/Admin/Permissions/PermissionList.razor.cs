using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Roles;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Permissions;

public partial class PermissionList
{
    [Inject] private IRoleService RoleService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private List<RoleDto>? _roles;
    private int _activeIndex;
    private int _previousIndex;
    private bool _isDirty;

    protected override async Task OnInitializedAsync()
    {
        var result = await RoleService.GetManageableRolesAsync();
        _roles = result.Success ? result.Data : [];
    }

    private async Task OnTabChangedAsync(int newIndex)
    {
        if (_isDirty && newIndex != _previousIndex)
        {
            var confirmed = await DialogService.ShowMessageBoxAsync(
                L["Permissions.DirtyConfirmTitle"],
                L["Permissions.DirtyConfirmMessage"],
                yesText: L["Common.Discard"],
                cancelText: L["Common.Cancel"]);

            if (confirmed == true)
            {
                _isDirty = false;
                _activeIndex = newIndex;
                _previousIndex = newIndex;
            }
            else
            {
                _activeIndex = _previousIndex;
            }
        }
        else
        {
            _previousIndex = newIndex;
            _activeIndex = newIndex;
        }

        StateHasChanged();
    }

    private void OnPanelDirtyChanged(bool isDirty)
    {
        _isDirty = isDirty;
    }
}
