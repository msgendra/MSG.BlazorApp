using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Localization;
using MudBlazor;
using MSG.BlazorApp.Application.Authorization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Users;

public partial class UserList
{
    [Inject] private IUserService UserService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private AuthenticationStateProvider AuthStateProvider { get; set; } = default!;
    [Inject] private ICurrentUserService CurrentUserService { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private List<UserDto> _users = [];
    private string _searchString = string.Empty;
    private bool _loading = true;
    private string? _currentUserId;

    protected override async Task OnInitializedAsync()
    {
        var auth = await AuthStateProvider.GetAuthenticationStateAsync();
        _currentUserId = auth.User.FindFirstValue(ClaimTypes.NameIdentifier);
        await LoadUsers();
    }

    /// <summary>Returns true when the current user can edit/deactivate the given target user
    /// based on role hierarchy (current level >= target level).</summary>
    private bool CanModifyUser(UserDto user)
    {
        var currentLevel = UserRoleLevel.GetLevel(CurrentUserService.Roles);
        var targetLevel = UserRoleLevel.GetLevel(user.Roles);
        return currentLevel >= targetLevel;
    }

    private async Task LoadUsers()
    {
        _loading = true;
        var result = await UserService.GetAllUsersAsync();
        _users = result.Data ?? [];
        _loading = false;
    }

    private bool FilterFunc(UserDto user) =>
        string.IsNullOrWhiteSpace(_searchString) ||
        user.FullName.Contains(_searchString, StringComparison.OrdinalIgnoreCase) ||
        (user.Email?.Contains(_searchString, StringComparison.OrdinalIgnoreCase) == true);

    private async Task OpenCreateDialog()
    {
        var dialog = await DialogService.ShowAsync<UserCreateDialog>(L["Users.CreateTitle"]);
        var result = await dialog.Result;
        if (result is { Canceled: false }) await LoadUsers();
    }

    private async Task OpenEditDialog(UserDto user)
    {
        var parameters = new DialogParameters<UserEditDialog> { { x => x.UserId, user.Id } };
        var dialog = await DialogService.ShowAsync<UserEditDialog>(L["Users.EditTitle"], parameters);
        var result = await dialog.Result;
        if (result is { Canceled: false }) await LoadUsers();
    }

    private async Task ToggleActive(UserDto user)
    {
        if (user.Id == _currentUserId) return;

        var result = await UserService.ToggleActiveAsync(user.Id);
        if (result.Success)
        {
            Notification.ShowSuccess(L["Msg.StatusUpdated"]);
            await LoadUsers();
        }
        else
        {
            Notification.ShowError(L["Msg.StatusUpdateFailed"]);
        }
    }

    private async Task DeleteUser(UserDto user)
    {
        if (user.Id == _currentUserId) return;

        var confirmed = await DialogService.ShowMessageBoxAsync(
            L["Users.DeleteConfirmTitle"],
            string.Format(L["Users.DeleteConfirmMessage"], user.FullName),
            yesText: L["Common.Delete"], cancelText: L["Common.Cancel"]);

        if (confirmed == true)
        {
            var result = await UserService.DeleteUserAsync(user.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(L["Msg.UserDeleted"]);
                await LoadUsers();
            }
            else
            {
                Notification.ShowError(L["Msg.UserDeleteFailed"]);
            }
        }
    }
}
