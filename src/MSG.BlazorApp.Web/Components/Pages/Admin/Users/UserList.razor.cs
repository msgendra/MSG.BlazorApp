using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Admin.Users;

public partial class UserList
{
    [Inject] private IUserService UserService { get; set; } = default!;
    [Inject] private IDialogService DialogService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private AuthenticationStateProvider AuthStateProvider { get; set; } = default!;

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
        var dialog = await DialogService.ShowAsync<UserCreateDialog>("Create User");
        var result = await dialog.Result;
        if (result is { Canceled: false }) await LoadUsers();
    }

    private async Task OpenEditDialog(UserDto user)
    {
        var parameters = new DialogParameters<UserEditDialog> { { x => x.UserId, user.Id } };
        var dialog = await DialogService.ShowAsync<UserEditDialog>("Edit User", parameters);
        var result = await dialog.Result;
        if (result is { Canceled: false }) await LoadUsers();
    }

    private async Task ToggleActive(UserDto user)
    {
        if (user.Id == _currentUserId) return;

        var result = await UserService.ToggleActiveAsync(user.Id);
        if (result.Success)
        {
            Notification.ShowSuccess(result.Message ?? "Status updated.");
            await LoadUsers();
        }
        else
        {
            Notification.ShowError(result.Message ?? "Failed.");
        }
    }

    private async Task DeleteUser(UserDto user)
    {
        if (user.Id == _currentUserId) return;

        var confirmed = await DialogService.ShowMessageBoxAsync(
            "Confirm Delete",
            $"Delete user {user.FullName}? This cannot be undone.",
            yesText: "Delete", cancelText: "Cancel");

        if (confirmed == true)
        {
            var result = await UserService.DeleteUserAsync(user.Id);
            if (result.Success)
            {
                Notification.ShowSuccess(result.Message ?? "User deleted.");
                await LoadUsers();
            }
            else
            {
                Notification.ShowError(result.Message ?? "Failed.");
            }
        }
    }
}
