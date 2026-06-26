using MSG.BlazorApp.Contracts.Users;
using MSG.BlazorApp.Web.Extensions;
using MSG.BlazorApp.Web.Themes;
using MudBlazor;

namespace MSG.BlazorApp.Web.Services;

public class UserSettingsState
{
    public MudTheme Theme { get; private set; } = AppThemes.Indigo;
    public bool IsDarkMode { get; private set; }
    public string SnackbarPositionClass { get; private set; } = Defaults.Classes.Position.TopRight;

    public event Action? OnChange;

    public void Initialize(UserSettingsDto settings)
    {
        (Theme, IsDarkMode) = AppThemes.Resolve(settings.Theme, settings.IsDarkMode);
        SnackbarPositionClass = settings.SnackbarPosition.ToPositionClass();
    }

    public void Apply(UserSettingsDto settings)
    {
        Initialize(settings);
        OnChange?.Invoke();
    }
}
