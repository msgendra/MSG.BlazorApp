using Ganss.Xss;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public static class PostContentSanitizer
{
    // Single shared instance: HtmlSanitizer's default allow-list (safe tags/attributes,
    // no <script>, no on* handlers, no javascript:/data: URIs) is exactly what a blog-post
    // WYSIWYG editor needs and is thread-safe for concurrent Sanitize() calls.
    private static readonly HtmlSanitizer Sanitizer = new();

    public static string Sanitize(string? html) =>
        string.IsNullOrEmpty(html) ? string.Empty : Sanitizer.Sanitize(html);
}
