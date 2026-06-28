using MudBlazor;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Web.Themes;

public static class AppThemes
{
    private static readonly IReadOnlyDictionary<(ThemePreference, FontFamily), MudTheme> _themes;

    static AppThemes()
    {
        var themes = new Dictionary<(ThemePreference, FontFamily), MudTheme>();
        foreach (ThemePreference pref in Enum.GetValues<ThemePreference>())
            foreach (FontFamily font in Enum.GetValues<FontFamily>())
                themes[(pref, font)] = BuildTheme(pref, font);
        _themes = themes;
    }

    public static MudTheme Indigo => _themes[(ThemePreference.Indigo, FontFamily.Roboto)];

    public static (MudTheme Theme, bool IsDarkMode) Resolve(
        ThemePreference preference, bool isDarkMode, FontFamily font = FontFamily.Roboto) =>
        (_themes[(preference, font)], isDarkMode);

    private static MudTheme BuildTheme(ThemePreference preference, FontFamily font) => new()
    {
        PaletteLight = GetPaletteLight(preference),
        PaletteDark  = GetPaletteDark(preference),
        Typography   = new Typography
        {
            Default   = new DefaultTypography   { FontFamily = GetFontStack(font) },
            H1        = new H1Typography        { FontFamily = GetFontStack(font) },
            H2        = new H2Typography        { FontFamily = GetFontStack(font) },
            H3        = new H3Typography        { FontFamily = GetFontStack(font) },
            H4        = new H4Typography        { FontFamily = GetFontStack(font), FontSize = "1.5rem" },
            H5        = new H5Typography        { FontFamily = GetFontStack(font) },
            H6        = new H6Typography        { FontFamily = GetFontStack(font) },
            Subtitle1 = new Subtitle1Typography { FontFamily = GetFontStack(font) },
            Subtitle2 = new Subtitle2Typography { FontFamily = GetFontStack(font) },
            Body1     = new Body1Typography     { FontFamily = GetFontStack(font) },
            Body2     = new Body2Typography     { FontFamily = GetFontStack(font) },
            Button    = new ButtonTypography    { FontFamily = GetFontStack(font) },
            Caption   = new CaptionTypography   { FontFamily = GetFontStack(font) },
            Overline  = new OverlineTypography  { FontFamily = GetFontStack(font) },
        }
    };

    private static PaletteLight GetPaletteLight(ThemePreference preference) => preference switch
    {
        ThemePreference.Teal => new PaletteLight
        {
            Primary           = "#00796B",
            Secondary         = "#FFA726",
            AppbarBackground  = "#00796B",
            DrawerBackground  = "#F5F5F5"
        },
        ThemePreference.Rose => new PaletteLight
        {
            Primary           = "#AD1457",
            Secondary         = "#7B1FA2",
            AppbarBackground  = "#AD1457",
            DrawerBackground  = "#F5F5F5"
        },
        _ => new PaletteLight
        {
            Primary           = "#3F51B5",
            Secondary         = "#009688",
            AppbarBackground  = "#3F51B5",
            DrawerBackground  = "#F5F5F5"
        }
    };

    private static PaletteDark GetPaletteDark(ThemePreference preference) => preference switch
    {
        ThemePreference.Teal => new PaletteDark
        {
            Primary          = "#4DB6AC",
            Secondary        = "#FFB74D",
            AppbarBackground = "#004D40"
        },
        ThemePreference.Rose => new PaletteDark
        {
            Primary          = "#F06292",
            Secondary        = "#CE93D8",
            AppbarBackground = "#880E4F"
        },
        _ => new PaletteDark
        {
            Primary          = "#7986CB",
            Secondary        = "#4DB6AC",
            AppbarBackground = "#283593"
        }
    };

    private static string[] GetFontStack(FontFamily font) => font switch
    {
        FontFamily.Inter         => ["Inter", "Helvetica", "Arial", "sans-serif"],
        FontFamily.Poppins       => ["Poppins", "Helvetica", "Arial", "sans-serif"],
        FontFamily.Montserrat    => ["Montserrat", "Helvetica", "Arial", "sans-serif"],
        FontFamily.SourceSansPro => ["Source Sans 3", "Helvetica", "Arial", "sans-serif"],
        FontFamily.BodoniModa    => ["Bodoni Moda", "Georgia", "Times New Roman", "serif"],
        _                        => ["Roboto", "Helvetica", "Arial", "sans-serif"]
    };
}
