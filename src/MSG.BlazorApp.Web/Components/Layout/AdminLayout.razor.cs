using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using MudBlazor;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Configuration;
using MSG.BlazorApp.Web.Services;
using MSG.BlazorApp.Web.Themes;

namespace MSG.BlazorApp.Web.Components.Layout;

public partial class AdminLayout : IDisposable
{
    [Inject] private IOptions<AppSettings> AppOptions { get; set; } = default!;
    [Inject] private ISnackbar Snackbar { get; set; } = default!;
    [Inject] private UserSessionState SessionState { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;

    [CascadingParameter] private Task<AuthenticationState> AuthState { get; set; } = default!;

    private MudTheme _theme = AppThemes.Indigo;
    private bool _isDarkMode;
    private bool _drawerOpen = true;

    protected override async Task OnInitializedAsync()
    {
        var auth = await AuthState;
        var user = auth.User;

        var settings = UserSettingsSerializer.Deserialize(user.FindFirstValue(AppClaimTypes.UserSettings));

        SessionState.Initialize(
            settings,
            user.FindFirstValue(AppClaimTypes.AvatarUrl),
            user.FindFirstValue(AppClaimTypes.FullName) ?? user.Identity?.Name);

        await JS.InvokeVoidAsync("blazorCulture.set", settings.CultureCode);

        SessionState.OnChange += OnSessionChanged;
        ApplySettings();
    }

    private void ApplySettings()
    {
        _theme = SessionState.Theme;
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
