namespace MSG.BlazorApp.Contracts.Users;

public class UpdateSettingsRequest
{
    public ThemePreference Theme { get; set; } = ThemePreference.Indigo;
    public bool IsDarkMode { get; set; } = false;
    public SnackbarPosition SnackbarPosition { get; set; } = SnackbarPosition.TopRight;
    public FontFamily FontFamily { get; set; } = FontFamily.Roboto;
    public string CultureCode { get; set; } = Localization.SupportedCultures.Default;
}
