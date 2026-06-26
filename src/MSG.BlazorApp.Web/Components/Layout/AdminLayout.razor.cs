using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Extensions;
using MSG.BlazorApp.Web.Themes;

namespace MSG.BlazorApp.Web.Components.Layout;

public partial class AdminLayout
{
    [Inject] private ISnackbar Snackbar { get; set; } = default!;

    [CascadingParameter] private Task<AuthenticationState> AuthState { get; set; } = default!;

    private MudTheme _theme = AppThemes.Indigo;
    private bool _isDarkMode;
    private bool _drawerOpen = true;

    protected override async Task OnInitializedAsync()
    {
        var auth = await AuthState;
        var json = auth.User.FindFirstValue(AppClaimTypes.UserSettings);

        var settings = json is not null
            ? JsonSerializer.Deserialize<UserSettingsDto>(json) ?? new UserSettingsDto()
            : new UserSettingsDto();

        (_theme, _isDarkMode) = AppThemes.Resolve(settings.Theme, settings.IsDarkMode);
        Snackbar.Configuration.PositionClass = settings.SnackbarPosition.ToPositionClass();
    }

    private void DrawerToggle() => _drawerOpen = !_drawerOpen;
}
