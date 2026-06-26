using MudBlazor;
using MSG.BlazorApp.Contracts.Users;

namespace MSG.BlazorApp.Web.Extensions;

public static class SnackbarPositionExtensions
{
    public static string ToPositionClass(this SnackbarPosition position) =>
        position switch
        {
            SnackbarPosition.TopLeft      => Defaults.Classes.Position.TopLeft,
            SnackbarPosition.TopCenter    => Defaults.Classes.Position.TopCenter,
            SnackbarPosition.BottomLeft   => Defaults.Classes.Position.BottomLeft,
            SnackbarPosition.BottomCenter => Defaults.Classes.Position.BottomCenter,
            SnackbarPosition.BottomRight  => Defaults.Classes.Position.BottomRight,
            _                             => Defaults.Classes.Position.TopRight
        };
}
