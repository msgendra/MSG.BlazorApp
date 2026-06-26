using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MSG.BlazorApp.Contracts.Common;

namespace MSG.BlazorApp.Web.Components.Shared;

public partial class UserAvatar
{
    [Inject] private AuthenticationStateProvider AuthStateProvider { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private string? _displayName;
    private string? _avatarUrl;

    protected override async Task OnInitializedAsync()
    {
        var auth = await AuthStateProvider.GetAuthenticationStateAsync();
        var user = auth.User;
        _displayName = user.FindFirst(AppClaimTypes.FullName)?.Value
                       ?? user.Identity?.Name;
        _avatarUrl = user.FindFirst(AppClaimTypes.AvatarUrl)?.Value;
    }

    private void NavigateToProfile() => Navigation.NavigateTo("/profile");
    private void Logout() => Navigation.NavigateTo("/logout", forceLoad: true);
}
