using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace MSG.BlazorApp.Web.Components.Shared;

public partial class UserAvatar
{
    [Inject] private AuthenticationStateProvider AuthStateProvider { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private string? _userName;

    protected override async Task OnInitializedAsync()
    {
        var auth = await AuthStateProvider.GetAuthenticationStateAsync();
        _userName = auth.User.Identity?.Name;
    }

    private void NavigateToProfile() => Navigation.NavigateTo("/profile");
    private void Logout() => Navigation.NavigateTo("/logout", forceLoad: true);
}
