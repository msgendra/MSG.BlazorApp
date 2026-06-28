using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Users;

public partial class UserEditDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
    [Parameter] public string UserId { get; set; } = string.Empty;

    [Inject] private IUserService UserService { get; set; } = default!;
    [Inject] private IRoleService RoleService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private AuthenticationStateProvider AuthStateProvider { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private readonly UpdateUserRequest _model = new();
    private List<string> _roles = [];
    private bool _loading = true;
    private bool _loadError;
    private bool _saving;
    private bool _isSelf;

    protected override async Task OnInitializedAsync()
    {
        var auth = await AuthStateProvider.GetAuthenticationStateAsync();
        var currentUserId = auth.User.FindFirstValue(ClaimTypes.NameIdentifier);
        _isSelf = UserId == currentUserId;

        var rolesResult = await RoleService.GetAllRoleNamesAsync();
        _roles = rolesResult.Data ?? ["Admin", "Manager", "User"];

        try
        {
            var userResult = await UserService.GetUserByIdAsync(UserId);
            if (userResult.Success && userResult.Data is not null)
            {
                var user = userResult.Data;
                _model.Id = user.Id;
                _model.TargetUserCurrentRole = user.Roles.FirstOrDefault() ?? string.Empty;
                _model.FirstName = user.FirstName ?? string.Empty;
                _model.LastName = user.LastName ?? string.Empty;
                _model.Email = user.Email;
                _model.IsActive = user.IsActive;
                _model.Role = user.Roles.FirstOrDefault() ?? "User";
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
            var result = await UserService.UpdateUserAsync(_model);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.UserUpdated"]);
                MudDialog.Close(DialogResult.Ok(true));
            }
            else
            {
                Notification.ShowError(L["Msg.UserUpdateFailed"]);
            }
        }
        finally
        {
            _saving = false;
        }
    }

    private void Cancel() => MudDialog.Cancel();
}
