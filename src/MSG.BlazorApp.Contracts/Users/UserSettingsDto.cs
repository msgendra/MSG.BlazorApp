namespace MSG.BlazorApp.Contracts.Users;

public record UserSettingsDto
{
    public ThemePreference Theme { get; init; } = ThemePreference.Indigo;
    public bool IsDarkMode { get; init; } = false;
    public SnackbarPosition SnackbarPosition { get; init; } = SnackbarPosition.TopRight;
    public FontFamily FontFamily { get; init; } = FontFamily.Roboto;
    public string CultureCode { get; init; } = Localization.SupportedCultures.Default;
}
