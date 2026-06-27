using System.Globalization;
using System.Text.RegularExpressions;

namespace MSG.BlazorApp.Web.Helpers;

public static class DatePickerHelper
{
    public static string Format =>
        Regex.Replace(
            Regex.Replace(
                CultureInfo.CurrentUICulture.DateTimeFormat.ShortDatePattern,
                @"(?<!d)d(?!d)", "dd"),
            @"(?<!M)M(?!M)", "MM");
}
