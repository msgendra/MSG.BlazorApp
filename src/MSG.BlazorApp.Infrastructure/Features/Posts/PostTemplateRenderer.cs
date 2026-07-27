using System.Globalization;
using System.Text.Encodings.Web;
using Fluid;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public class PostTemplateRenderer : IPostTemplateRenderer
{
    private readonly FluidParser _parser;
    private readonly TemplateOptions _templateOptions;
    private readonly IFileProvider _fileProvider;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly string _appBaseUrl;

    public PostTemplateRenderer(
        IOptions<PostTemplateSettings> settings,
        IOptions<EmailSettings> emailSettings,
        IStringLocalizer<SharedResource> localizer)
    {
        _localizer = localizer;
        _appBaseUrl = emailSettings.Value.AppBaseUrl;

        var templatesPath = Path.IsPathRooted(settings.Value.TemplatesPath)
            ? settings.Value.TemplatesPath
            : Path.Combine(AppContext.BaseDirectory, settings.Value.TemplatesPath);

        Directory.CreateDirectory(templatesPath);

        _parser = new FluidParser();
        _fileProvider = new PhysicalFileProvider(templatesPath);
        _templateOptions = new TemplateOptions { FileProvider = _fileProvider };
        _templateOptions.MemberAccessStrategy.IgnoreCasing = true;
    }

    public IReadOnlyList<string> GetAvailableTemplateIds() =>
        _fileProvider.GetDirectoryContents("")
            .Where(f => !f.IsDirectory && f.Name.EndsWith(".liquid", StringComparison.OrdinalIgnoreCase))
            .Select(f => f.Name[..^".liquid".Length])
            .OrderBy(id => id)
            .ToList();

    public async Task<string> RenderAsync(string templateId, PostDetailDto post, CancellationToken ct = default)
    {
        var fileName = $"{templateId}.liquid";
        var fileInfo = _fileProvider.GetFileInfo(fileName);
        if (!fileInfo.Exists)
            throw new FileNotFoundException($"Post template '{fileName}' not found.");

        string source;
        using (var stream = fileInfo.CreateReadStream())
        using (var reader = new StreamReader(stream))
            source = await reader.ReadToEndAsync(ct);

        if (!_parser.TryParse(source, out var template, out var error))
            throw new InvalidOperationException($"Failed to parse post template '{fileName}': {error}");

        var multimedia = post.Multimedia.Select(m => new
        {
            url = m.FileUrl,
            title = m.Name,
            type = m.MediaType.ToString()
        }).ToList();

        // The featured image for templates that want a single hero/cover image instead of
        // (or in addition to) looping the full gallery: the item marked IsPrimary, falling
        // back to the first item in display order, or null when the post has no multimedia.
        var primaryMedia = post.Multimedia.FirstOrDefault(m => m.IsPrimary) ?? post.Multimedia.FirstOrDefault();
        var mainMedia = primaryMedia is null
            ? null
            : new { url = primaryMedia.FileUrl, title = primaryMedia.Name, type = primaryMedia.MediaType.ToString() };

        // Static template labels (e.g. "Published on", "By") must match the POST's own
        // language, not whatever culture the visitor's browser/cookie happens to be in --
        // a Spanish post should always read "Publicado el", even to an English-culture
        // visitor. IStringLocalizer resolves via the ambient CultureInfo.CurrentUICulture,
        // so it's swapped for the duration of this lookup and restored immediately after
        // (safe under concurrent requests: CurrentUICulture flows per async call context,
        // not shared across them, even though this renderer is a singleton).
        var postCulture = new CultureInfo(
            SupportedCultures.All.Contains(post.Language) ? post.Language : SupportedCultures.Default);

        string publishedOnLabel, byLabel;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = postCulture;
            publishedOnLabel = _localizer["Posts.TemplatePublishedOn"];
            byLabel = _localizer["Posts.TemplateBy"];
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalUiCulture;
        }

        var labels = new { published_on = publishedOnLabel, by = byLabel };

        // "o" (round-trip) format always includes a timezone designator (Z for Utc), which
        // Fluid's `date` filter isn't a reliable source of -- this is computed directly in
        // C# rather than via Liquid date math, purely for the <time datetime="..."> attribute.
        var createdAtIso = post.CreatedAt.ToString("o", CultureInfo.InvariantCulture);

        var canonicalUrl = !string.IsNullOrEmpty(post.Seo.CanonicalUrl)
            ? post.Seo.CanonicalUrl
            : $"{_appBaseUrl.TrimEnd('/')}/posts/{post.SeoUrl}";

        var description = !string.IsNullOrEmpty(post.Seo.MetaDescription)
            ? post.Seo.MetaDescription
            : post.ShortDescription;

        var imageUrl = !string.IsNullOrEmpty(post.Seo.OgImageUrl)
            ? ToAbsoluteUrl(post.Seo.OgImageUrl)
            : (primaryMedia is not null ? ToAbsoluteUrl(primaryMedia.FileUrl) : string.Empty);

        // A Dictionary (not an anonymous type) because JSON-LD's "@context"/"@type"/"@id"
        // keys aren't valid C# identifiers -- anonymous types can't carry them, but a
        // dictionary's string keys aren't restricted to identifier syntax.
        var structuredData = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "BlogPosting",
            ["headline"] = post.Title,
            ["description"] = description,
            ["author"] = new Dictionary<string, object?> { ["@type"] = "Person", ["name"] = post.Author },
            ["datePublished"] = createdAtIso,
            ["mainEntityOfPage"] = new Dictionary<string, object?> { ["@type"] = "WebPage", ["@id"] = canonicalUrl }
        };
        if (!string.IsNullOrEmpty(imageUrl))
        {
            structuredData["image"] = imageUrl;
        }

        var seo = new { structured_data = structuredData };

        var postModel = new
        {
            title = post.Title,
            author = post.Author,
            created_at = post.CreatedAt,
            created_at_iso = createdAtIso,
            content_html = post.ContentHtml,
            multimedia,
            main_media = mainMedia,
            labels,
            seo
        };

        var model = new { post = postModel };

        // Fluid's TemplateContext only grants free ("AllowModelMembers") access to the
        // root model's own properties; nested objects (post.*, and each multimedia item
        // reached via post.multimedia) must have their runtime type explicitly registered
        // with MemberAccessStrategy or their members resolve to empty/nil.
        _templateOptions.MemberAccessStrategy.Register(postModel.GetType());
        // main_media shares the exact same anonymous shape (url, title, type) as each
        // multimedia list item, so this single registration covers both.
        _templateOptions.MemberAccessStrategy.Register(multimedia.GetType().GetGenericArguments()[0]);
        _templateOptions.MemberAccessStrategy.Register(labels.GetType());
        _templateOptions.MemberAccessStrategy.Register(seo.GetType());

        // Controls the `date` filter's month-name formatting (e.g. %B) so it also matches
        // the post's language -- distinct from CultureInfo.CurrentUICulture above, which
        // only governs the resx label lookup. TemplateContext is created fresh per call,
        // so setting this here (rather than on the shared _templateOptions) is safe under
        // concurrent renders of posts in different languages.
        var context = new TemplateContext(model, _templateOptions) { CultureInfo = postCulture };
        var writer = new StringWriter();
        await template.RenderAsync(writer, HtmlEncoder.Default, context);
        return writer.ToString();
    }

    private string ToAbsoluteUrl(string? url)
    {
        if (string.IsNullOrEmpty(url))
            return string.Empty;
        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return url;
        return $"{_appBaseUrl.TrimEnd('/')}{url}";
    }
}
