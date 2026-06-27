using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Permissions;

public partial class PermissionRolePanel
{
    [Parameter] public string RoleId { get; set; } = string.Empty;
    [Parameter] public EventCallback<bool> IsDirtyChanged { get; set; }

    [Inject] private IPermissionService PermissionService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private bool _loading = true;
    private bool _saving;
    private List<PermissionRow> _rows = [];

    private class PermissionRow
    {
        public string Feature { get; set; } = string.Empty;
        public bool CanView { get; set; }
        public bool CanAdd { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
    }

    protected override async Task OnParametersSetAsync()
    {
        if (string.IsNullOrEmpty(RoleId)) return;

        _loading = true;
        _rows = [];
        StateHasChanged();

        var result = await PermissionService.GetRolePermissionsAsync(RoleId);
        if (result.Success)
        {
            _rows = result.Data!.Select(dto => new PermissionRow
            {
                Feature   = dto.Feature,
                CanView   = dto.CanView,
                CanAdd    = dto.CanAdd,
                CanEdit   = dto.CanEdit,
                CanDelete = dto.CanDelete
            }).ToList();
        }

        _loading = false;
    }

    private async Task NotifyDirtyAsync() =>
        await IsDirtyChanged.InvokeAsync(true);

    private async Task SaveAsync()
    {
        _saving = true;
        try
        {
            var request = new SaveRolePermissionsRequest(
                RoleId,
                _rows.Select(r => new FeaturePermissionDto(
                    r.Feature, r.CanView, r.CanAdd, r.CanEdit, r.CanDelete)).ToList());

            var result = await PermissionService.SaveRolePermissionsAsync(request);

            if (result.Success)
            {
                Notification.ShowSuccess(L["Permissions.SaveSuccess"]);
                await IsDirtyChanged.InvokeAsync(false);
            }
            else
            {
                Notification.ShowError(result.Message ?? L["Permissions.SaveError"]);
            }
        }
        finally
        {
            _saving = false;
        }
    }
}
