using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Extensions;
using MSG.BlazorApp.Web.Themes;
using MudBlazor;

namespace MSG.BlazorApp.Web.Services;

public class UserSessionState
{
    public MudTheme Theme { get; private set; } = AppThemes.Indigo;
    public bool IsDarkMode { get; private set; }
    public string SnackbarPositionClass { get; private set; } = Defaults.Classes.Position.TopRight;
    public string? AvatarUrl { get; private set; }
    public string? DisplayName { get; private set; }

    public event Action? OnChange;

    public void Initialize(UserSettingsDto settings, string? avatarUrl, string? displayName)
    {
        (Theme, IsDarkMode) = AppThemes.Resolve(settings.Theme, settings.IsDarkMode, settings.FontFamily);
        SnackbarPositionClass = settings.SnackbarPosition.ToPositionClass();
        AvatarUrl = avatarUrl;
        DisplayName = displayName;
    }

    public void ApplySettings(UserSettingsDto settings)
    {
        (Theme, IsDarkMode) = AppThemes.Resolve(settings.Theme, settings.IsDarkMode, settings.FontFamily);
        SnackbarPositionClass = settings.SnackbarPosition.ToPositionClass();
        OnChange?.Invoke();
    }

    public void ApplyAvatar(string? avatarUrl)
    {
        AvatarUrl = avatarUrl;
        OnChange?.Invoke();
    }
}
