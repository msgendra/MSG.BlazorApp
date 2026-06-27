using System.Net;
using System.Text.RegularExpressions;

namespace MSG.BlazorApp.Infrastructure.Email;

internal static class EmailHtmlHelper
{
    private static readonly Regex HtmlTagRegex = new(@"<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);

    public static string StripHtmlTags(string html)
    {
        var text = HtmlTagRegex.Replace(html, " ");
        text = WhitespaceRegex.Replace(text, " ").Trim();
        return WebUtility.HtmlDecode(text);
    }
}
