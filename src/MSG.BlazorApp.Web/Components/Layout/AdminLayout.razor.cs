using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Services;
using MSG.BlazorApp.Web.Themes;

namespace MSG.BlazorApp.Web.Components.Layout;

public partial class AdminLayout : IDisposable
{
    [Inject] private ISnackbar Snackbar { get; set; } = default!;
    [Inject] private UserSettingsState SettingsState { get; set; } = default!;

    [CascadingParameter] private Task<AuthenticationState> AuthState { get; set; } = default!;

    private MudTheme _theme = AppThemes.Indigo;
    private bool _isDarkMode;
    private bool _drawerOpen = true;

    protected override async Task OnInitializedAsync()
    {
        var auth = await AuthState;
        var json = auth.User.FindFirstValue(AppClaimTypes.UserSettings);

        SettingsState.Initialize(UserSettingsSerializer.Deserialize(json));
        SettingsState.OnChange += OnSettingsChanged;

        ApplySettings();
    }

    private void ApplySettings()
    {
        _theme = SettingsState.Theme;
        _isDarkMode = SettingsState.IsDarkMode;
        Snackbar.Configuration.PositionClass = SettingsState.SnackbarPositionClass;
    }

    private void OnSettingsChanged()
    {
        ApplySettings();
        InvokeAsync(StateHasChanged);
    }

    private void DrawerToggle() => _drawerOpen = !_drawerOpen;

    public void Dispose() => SettingsState.OnChange -= OnSettingsChanged;
}
