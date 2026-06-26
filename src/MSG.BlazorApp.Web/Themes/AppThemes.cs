using MudBlazor;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Web.Themes;

public static class AppThemes
{
    public static MudTheme Indigo { get; } = new MudTheme
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#3F51B5",
            Secondary = "#009688",
            AppbarBackground = "#3F51B5",
            DrawerBackground = "#F5F5F5"
        },
        PaletteDark = new PaletteDark
        {
            Primary = "#7986CB",
            Secondary = "#4DB6AC",
            AppbarBackground = "#283593"
        }
    };

    public static MudTheme Teal { get; } = new MudTheme
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#00796B",
            Secondary = "#FFA726",
            AppbarBackground = "#00796B",
            DrawerBackground = "#F5F5F5"
        },
        PaletteDark = new PaletteDark
        {
            Primary = "#4DB6AC",
            Secondary = "#FFB74D",
            AppbarBackground = "#004D40"
        }
    };

    public static MudTheme Rose { get; } = new MudTheme
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#AD1457",
            Secondary = "#7B1FA2",
            AppbarBackground = "#AD1457",
            DrawerBackground = "#F5F5F5"
        },
        PaletteDark = new PaletteDark
        {
            Primary = "#F06292",
            Secondary = "#CE93D8",
            AppbarBackground = "#880E4F"
        }
    };

    public static (MudTheme Theme, bool IsDarkMode) Resolve(ThemePreference preference, bool isDarkMode) =>
        preference switch
        {
            ThemePreference.Teal => (Teal, isDarkMode),
            ThemePreference.Rose => (Rose, isDarkMode),
            _                    => (Indigo, isDarkMode)
        };
}
