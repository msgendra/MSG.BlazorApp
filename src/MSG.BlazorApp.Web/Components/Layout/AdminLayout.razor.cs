using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Services;
using MSG.BlazorApp.Web.Themes;

namespace MSG.BlazorApp.Web.Components.Layout;

public partial class AdminLayout : IDisposable
{
    [Inject] private ISnackbar Snackbar { get; set; } = default!;
    [Inject] private IProfileService ProfileService { get; set; } = default!;
    [Inject] private UserSessionState SessionState { get; set; } = default!;

    [CascadingParameter] private Task<AuthenticationState> AuthState { get; set; } = default!;

    private MudTheme _theme = AppThemes.Indigo;
    private bool _isDarkMode;
    private bool _drawerOpen = true;

    protected override async Task OnInitializedAsync()
    {
        var auth = await AuthState;
        var userId = auth.User.FindFirstValue(ClaimTypes.NameIdentifier);

        UserSettingsDto settings;
        string? avatarUrl;
        string? displayName;

        if (userId is not null)
        {
            var result = await ProfileService.GetProfileAsync(userId);
            if (result.Success && result.Data is not null)
            {
                settings     = result.Data.Settings ?? new UserSettingsDto();
                avatarUrl    = result.Data.Avatar;
                displayName  = result.Data.FullName;
            }
            else
            {
                // Fall back to claims if DB call fails
                settings     = UserSettingsSerializer.Deserialize(auth.User.FindFirstValue(AppClaimTypes.UserSettings));
                avatarUrl    = auth.User.FindFirstValue(AppClaimTypes.AvatarUrl);
                displayName  = auth.User.FindFirstValue(AppClaimTypes.FullName) ?? auth.User.Identity?.Name;
            }
        }
        else
        {
            settings    = new UserSettingsDto();
            avatarUrl   = null;
            displayName = null;
        }

        SessionState.Initialize(settings, avatarUrl, displayName);
        SessionState.OnChange += OnSessionChanged;
        ApplySettings();
    }

    private void ApplySettings()
    {
        _theme    = SessionState.Theme;
        _isDarkMode = SessionState.IsDarkMode;
        Snackbar.Configuration.PositionClass = SessionState.SnackbarPositionClass;
    }

    private void OnSessionChanged()
    {
        ApplySettings();
        InvokeAsync(StateHasChanged);
    }

    private void DrawerToggle() => _drawerOpen = !_drawerOpen;

    public void Dispose() => SessionState.OnChange -= OnSessionChanged;
}
