using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Shared;

public partial class UserAvatar : IDisposable
{
    [Inject] private UserSessionState SessionState { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;

    private string? _avatarUrl => SessionState.AvatarUrl;
    private string? _displayName => SessionState.DisplayName;

    protected override void OnInitialized() => SessionState.OnChange += StateHasChanged;

    private void NavigateToProfile() => Navigation.NavigateTo("/profile");
    private void Logout() => Navigation.NavigateTo("/logout", forceLoad: true);

    public void Dispose() => SessionState.OnChange -= StateHasChanged;
}
