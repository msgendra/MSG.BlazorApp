# Posts Public UX Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Redesign the Posts public list card, the two Post Liquid templates (`default`/`post-with-gallery`), add an interactive gallery carousel for the gallery template, and add on-page SEO (semantic HTML + JSON-LD) to both templates.

**Architecture:** Additive to the existing static-SSR Posts pages and save-time `PreRenderedLiquidHtml` baking — no new render modes, no change to `PostService`. `PostTemplateRenderer` gains a few new Liquid-model fields (`created_at_iso`, `seo.structured_data`) built from data that already exists on `PostDetailDto`, reusing `EmailSettings.AppBaseUrl` (already a de-facto site base URL elsewhere in this codebase) rather than adding a new setting. A new `PostGalleryCarousel` component (structural copy of `ItemGalleryCarousel`) renders as an interactive island in `PostViewer.razor`, gated on `SelectedTemplateId`.

**Tech Stack:** .NET 10, Blazor Server (static SSR for these pages), MudBlazor 9.7.0, Fluid (Liquid templating, confirmed built-in `json` filter available), xUnit + FluentAssertions + Moq.

## Global Constraints

- No bUnit/component tests in this codebase — Razor pages/components verified by build + manual browser check only.
- After every task that changes product code: build (`dotnet build MSG.BlazorApp.slnx`) and run tests (`dotnet test MSG.BlazorApp.slnx`) before moving on.
- CSS must reference MudBlazor's CSS custom properties (`--mud-palette-*`, `--mud-elevation-*`, `--mud-default-borderradius`), same confirmed names as the Items work: `--mud-palette-primary`, `--mud-palette-primary-text`, `--mud-palette-text-primary`, `--mud-palette-text-secondary`, `--mud-palette-surface`, `--mud-palette-background`, `--mud-palette-lines-default`.
- These public Posts pages have no `@rendermode` directive (static SSR) except the new `PostGalleryCarousel`, which — like `ItemGalleryCarousel` — is its own `@rendermode="InteractiveServer"` interactive island.
- Fluid's `json` filter output must be chained with `| raw` (`{{ value | json | raw }}`) or the outer `HtmlEncoder.Default` passed to `template.RenderAsync` will corrupt `<`/`>`/`&` inside the serialized JSON — confirmed via Fluid's own docs and this codebase's existing `content_html | raw` precedent.
- Spec: `docs/superpowers/specs/2026-07-26-posts-public-ux-design.md`.

---

### Task 1: `PostTemplateRenderer` — SEO model fields

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostTemplateRenderer.cs`
- Test: `tests/MSG.BlazorApp.Tests/Features/Posts/PostTemplateRendererTests.cs`

**Interfaces:**
- Consumes: `PostDetailDto.SeoUrl`, `.ShortDescription`, `.Seo.CanonicalUrl`, `.Seo.MetaDescription`, `.Seo.OgImageUrl` (all pre-existing), `EmailSettings.AppBaseUrl` (pre-existing, `src/MSG.BlazorApp.Infrastructure/Settings/EmailSettings.cs`).
- Produces: two new fields on the Liquid `post` model — `post.created_at_iso` (string, ISO-8601) and `post.seo.structured_data` (a `Dictionary<string, object?>` serializable via Fluid's `json` filter) — consumed by Task 2's templates.

- [ ] **Step 1: Write the failing tests**

Update the test file's `CreateSut` helper to also supply `EmailSettings`, and add the `using`:

```csharp
using MSG.BlazorApp.Infrastructure.Settings;
```

```csharp
private PostTemplateRenderer CreateSut(string appBaseUrl = "https://example.com") =>
    new(
        Options.Create(new PostTemplateSettings { TemplatesPath = _tempDir }),
        Options.Create(new EmailSettings { AppBaseUrl = appBaseUrl }),
        _localizer.Object);
```

This changes `PostTemplateRenderer`'s constructor signature, so every existing `CreateSut()` call site in this file keeps working unchanged (default parameter) — no other test in the file needs editing.

Add these new `[Fact]` methods to the class:

```csharp
[Fact]
public async Task RenderAsync_ExposesCreatedAtIso_AsIso8601String()
{
    File.WriteAllText(Path.Combine(_tempDir, "default.liquid"), "{{ post.created_at_iso }}");
    var post = new PostDetailDto
    {
        Title = "T", Author = "A", ContentHtml = "<p>x</p>",
        CreatedAt = new DateTime(2026, 3, 15, 10, 30, 0, DateTimeKind.Utc)
    };

    var result = await CreateSut().RenderAsync("default", post, CancellationToken.None);

    result.Should().Be("2026-03-15T10:30:00.0000000Z");
}

[Fact]
public async Task RenderAsync_StructuredData_ContainsBlogPostingFields()
{
    File.WriteAllText(Path.Combine(_tempDir, "default.liquid"), "{{ post.seo.structured_data | json | raw }}");
    var post = new PostDetailDto
    {
        Title = "My Title",
        Author = "Ana",
        ContentHtml = "<p>Body</p>",
        ShortDescription = "A short summary",
        SeoUrl = "my-title",
        CreatedAt = new DateTime(2026, 3, 15, 0, 0, 0, DateTimeKind.Utc)
    };

    var result = await CreateSut("https://example.com").RenderAsync("default", post, CancellationToken.None);

    result.Should().Contain("\"@type\":\"BlogPosting\"");
    result.Should().Contain("\"headline\":\"My Title\"");
    result.Should().Contain("\"description\":\"A short summary\"");
    result.Should().Contain("\"name\":\"Ana\"");
    result.Should().Contain("\"@id\":\"https://example.com/posts/my-title\"");
}

[Fact]
public async Task RenderAsync_StructuredData_UsesExplicitCanonicalUrl_WhenSet()
{
    File.WriteAllText(Path.Combine(_tempDir, "default.liquid"), "{{ post.seo.structured_data | json | raw }}");
    var post = new PostDetailDto
    {
        Title = "T", Author = "A", ContentHtml = "<p>x</p>", SeoUrl = "slug",
        Seo = new SeoMetadataDto { CanonicalUrl = "https://custom.example/my-post" }
    };

    var result = await CreateSut("https://example.com").RenderAsync("default", post, CancellationToken.None);

    result.Should().Contain("\"@id\":\"https://custom.example/my-post\"");
    result.Should().NotContain("example.com/posts/slug");
}

[Fact]
public async Task RenderAsync_StructuredData_ImageFallsBackToMainMedia_WhenNoOgImageSet()
{
    File.WriteAllText(Path.Combine(_tempDir, "default.liquid"), "{{ post.seo.structured_data | json | raw }}");
    var post = new PostDetailDto
    {
        Title = "T", Author = "A", ContentHtml = "<p>x</p>",
        Multimedia =
        [
            new PostMultimediaDto { Name = "Cover", FileUrl = "/uploads/Posts/cover.jpg", MediaType = MSG.BlazorApp.Domain.Enums.MediaType.Image, IsPrimary = true }
        ]
    };

    var result = await CreateSut("https://example.com").RenderAsync("default", post, CancellationToken.None);

    result.Should().Contain("\"image\":\"https://example.com/uploads/Posts/cover.jpg\"");
}

[Fact]
public async Task RenderAsync_StructuredData_OmitsImageKey_WhenNoImageAvailable()
{
    File.WriteAllText(Path.Combine(_tempDir, "default.liquid"), "{{ post.seo.structured_data | json | raw }}");
    var post = new PostDetailDto { Title = "T", Author = "A", ContentHtml = "<p>x</p>" };

    var result = await CreateSut("https://example.com").RenderAsync("default", post, CancellationToken.None);

    result.Should().NotContain("\"image\"");
}

[Fact]
public async Task RenderAsync_StructuredData_UsesOgImageUrl_AlreadyAbsolute_Unchanged()
{
    File.WriteAllText(Path.Combine(_tempDir, "default.liquid"), "{{ post.seo.structured_data | json | raw }}");
    var post = new PostDetailDto
    {
        Title = "T", Author = "A", ContentHtml = "<p>x</p>",
        Seo = new SeoMetadataDto { OgImageUrl = "https://cdn.example/already-absolute.jpg" }
    };

    var result = await CreateSut("https://example.com").RenderAsync("default", post, CancellationToken.None);

    result.Should().Contain("\"image\":\"https://cdn.example/already-absolute.jpg\"");
}
```

- [ ] **Step 2: Run the new tests and confirm they fail**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~PostTemplateRendererTests"`
Expected: compile error (constructor signature mismatch) or FAIL — `post.created_at_iso`/`post.seo` don't exist yet.

- [ ] **Step 3: Implement the renderer changes**

Replace the full contents of `src/MSG.BlazorApp.Infrastructure/Features/Posts/PostTemplateRenderer.cs`:

```csharp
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
```

- [ ] **Step 4: Run the new tests and confirm they pass**

Run: `dotnet test MSG.BlazorApp.slnx --filter "FullyQualifiedName~PostTemplateRendererTests"`
Expected: PASS (all cases, including the pre-existing ones — the constructor's new parameter has no default in production code, but every test call site goes through the updated `CreateSut` helper).

- [ ] **Step 5: Run the full test suite (regression check)**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: all tests pass. Also grep for any other production (non-test) call site constructing `PostTemplateRenderer` directly (DI registration in `AddPostsFeature` resolves constructor params automatically — confirm it doesn't also new up the class manually anywhere):

Run: `grep -rn "new PostTemplateRenderer" src/`
Expected: no matches outside DI container resolution.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Features/Posts/PostTemplateRenderer.cs tests/MSG.BlazorApp.Tests/Features/Posts/PostTemplateRendererTests.cs
git commit -m "feat: expose created_at_iso and JSON-LD structured data to Post Liquid templates"
```

---

### Task 2: Redesign the two Post Liquid templates

**Files:**
- Modify: `src/MSG.BlazorApp.Infrastructure/Templates/Posts/default.liquid`
- Modify: `src/MSG.BlazorApp.Infrastructure/Templates/Posts/post-with-gallery.liquid`

**Interfaces:**
- Consumes: `post.title`, `post.author`, `post.created_at` (existing), `post.created_at_iso`, `post.seo.structured_data` (Task 1), `post.main_media`, `post.content_html` (existing).
- Produces: CSS class hooks `post-detail`, `post-detail__header`, `post-detail__title`, `post-detail__meta`, `post-detail__author`, `post-detail__date`, `post-detail__hero-figure`, `post-detail__hero`, `post-detail__hero-caption`, `post-detail__content` — consumed by Task 5's stylesheet.

- [ ] **Step 1: Redesign `default.liquid`**

```liquid
{% comment %} src/MSG.BlazorApp.Infrastructure/Templates/Posts/default.liquid {% endcomment %}
<div class="post-detail">
	<header class="post-detail__header">
		<h1 class="post-detail__title">{{ post.title }}</h1>
		<div class="post-detail__meta">
			<span class="post-detail__author">{{ post.labels.by }} {{ post.author }}</span>
			<time class="post-detail__date" datetime="{{ post.created_at_iso }}">{{ post.labels.published_on }} {{ post.created_at | date: "%B %d, %Y" }}</time>
		</div>
	</header>

	{% if post.main_media %}
	<figure class="post-detail__hero-figure">
		<img class="post-detail__hero" src="{{ post.main_media.url }}" alt="{{ post.main_media.title }}" loading="lazy" decoding="async" />
		{% if post.main_media.title != "" %}
		<figcaption class="post-detail__hero-caption">{{ post.main_media.title }}</figcaption>
		{% endif %}
	</figure>
	{% endif %}

	<div class="post-detail__content">
		{{ post.content_html | raw }}
	</div>
</div>
<script type="application/ld+json">{{ post.seo.structured_data | json | raw }}</script>
```

- [ ] **Step 2: Redesign `post-with-gallery.liquid`**

```liquid
{% comment %} src/MSG.BlazorApp.Infrastructure/Templates/Posts/post-with-gallery.liquid {% endcomment %}
<div class="post-detail">
	<header class="post-detail__header">
		<h1 class="post-detail__title">{{ post.title }}</h1>
		<div class="post-detail__meta">
			<span class="post-detail__author">{{ post.labels.by }} {{ post.author }}</span>
			<time class="post-detail__date" datetime="{{ post.created_at_iso }}">{{ post.labels.published_on }} {{ post.created_at | date: "%B %d, %Y" }}</time>
		</div>
	</header>

	<div class="post-detail__content">
		{{ post.content_html | raw }}
	</div>
</div>
<script type="application/ld+json">{{ post.seo.structured_data | json | raw }}</script>
```

Note: no hero image or image loop here — `PostGalleryCarousel` (Task 3), rendered by `PostViewer.razor` (Task 4) before this HTML block, replaces that visual slot for this template.

- [ ] **Step 3: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: builds with no errors (Liquid files aren't compiled; this just confirms nothing else broke).

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Infrastructure/Templates/Posts/default.liquid src/MSG.BlazorApp.Infrastructure/Templates/Posts/post-with-gallery.liquid
git commit -m "feat: redesign default/post-with-gallery Liquid templates with SEO and semantic HTML"
```

---

### Task 3: `PostGalleryCarousel` component

**Files:**
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostGalleryCarousel.razor`
- Create: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostGalleryCarousel.razor.cs`

**Interfaces:**
- Produces: `PostGalleryCarousel` component, parameters `ImageUrls` (`IReadOnlyList<string>`, default `[]`) and `AltText` (`string`, default `""`) — consumed by Task 4's `PostViewer.razor`.

- [ ] **Step 1: Create the component markup**

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostGalleryCarousel.razor *@
@rendermode @(new InteractiveServerRenderMode())
@if (ImageUrls.Count > 0)
{
    <MudCarousel Class="post-gallery-carousel" ItemsSource="@ImageUrls" TData="string"
                 ShowArrows="true" ShowBullets="@(ImageUrls.Count > 1)" AutoCycle="false"
                 Style="height:400px;">
        <ItemTemplate>
            <img src="@context" alt="@AltText" style="width:100%;height:100%;object-fit:contain;" />
        </ItemTemplate>
    </MudCarousel>
}
```

- [ ] **Step 2: Create the code-behind**

```csharp
using Microsoft.AspNetCore.Components;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public partial class PostGalleryCarousel
{
    [Parameter] public IReadOnlyList<string> ImageUrls { get; set; } = [];
    [Parameter] public string AltText { get; set; } = string.Empty;
}
```

- [ ] **Step 3: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: builds with no errors.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostGalleryCarousel.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostGalleryCarousel.razor.cs
git commit -m "feat: add PostGalleryCarousel component for the post-with-gallery template"
```

---

### Task 4: Wire `PostViewer.razor` — duplicate-title fix, carousel gating, card redesign

**Files:**
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor.cs`

**Interfaces:**
- Consumes: `PostGalleryCarousel` (Task 3), `PostDetailDto.SelectedTemplateId`/`.PreRenderedLiquidHtml`/`.Multimedia` (existing).
- Produces: `PostViewer.GalleryImageUrls` (`IReadOnlyList<string>`) — internal to this component only.

- [ ] **Step 1: Add `GalleryImageUrls` to the code-behind**

Replace the full contents of `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor.cs`:

```csharp
using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public enum ArticleViewMode { Card, ListItem, Detail }

public partial class PostViewer
{
    [Parameter] public ArticleViewMode Mode { get; set; } = ArticleViewMode.Card;
    [Parameter] public PostListItemDto? ListItem { get; set; }
    [Parameter] public PostDetailDto? Detail { get; set; }
    [Parameter] public bool ShowActiveBadge { get; set; } = true;

    private const string GalleryTemplateId = "post-with-gallery";

    private bool ShowGalleryCarousel =>
        string.Equals(Detail?.SelectedTemplateId, GalleryTemplateId, StringComparison.OrdinalIgnoreCase)
        && GalleryImageUrls.Count > 0;

    private IReadOnlyList<string> GalleryImageUrls =>
        Detail?.Multimedia
            .Where(m => m.MediaType == MediaType.Image)
            .OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.DisplayOrder)
            .Select(m => m.FileUrl)
            .ToList()
        ?? [];
}
```

- [ ] **Step 2: Update the markup — Card case redesign + Detail case fix**

Replace the full contents of `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor`:

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor *@
@using MSG.BlazorApp.Domain.Enums

@switch (Mode)
{
    case ArticleViewMode.Card when ListItem is not null:
        <MudCard Class="post-card">
            <div class="post-card__media">
                @if (!string.IsNullOrEmpty(ListItem.FeaturedImage))
                {
                    <img src="@ListItem.FeaturedImage" alt="@ListItem.Title" loading="lazy" decoding="async" />
                }
            </div>
            <MudCardContent Class="post-card__body">
                <MudText Typo="Typo.h6" Class="post-card__title">@ListItem.Title</MudText>
                <MudText Typo="Typo.body2" Class="post-card__description">
                    @ListItem.ShortDescription
                </MudText>
                <div class="post-card__meta">
                    <MudText Typo="Typo.caption">@ListItem.Author</MudText>
                    <MudChip T="string" Size="Size.Small">@ListItem.Language</MudChip>
                    @if (ShowActiveBadge)
                    {
                        <MudChip T="string" Size="Size.Small" Color="@(ListItem.IsCurrentlyActive ? Color.Success : Color.Default)">
                            @(ListItem.IsCurrentlyActive ? "Active" : "Inactive")
                        </MudChip>
                    }
                </div>
            </MudCardContent>
        </MudCard>
        break;

    case ArticleViewMode.ListItem when ListItem is not null:
        <div class="d-flex align-center justify-space-between pa-2">
            <div>
                <MudText Typo="Typo.subtitle1">@ListItem.Title</MudText>
                <MudText Typo="Typo.caption">@ListItem.Author &middot; @ListItem.SeoUrl</MudText>
            </div>
            <MudText Typo="Typo.caption">
                @(ListItem.ValidFrom?.ToString("d") ?? "-") &ndash; @(ListItem.ValidTo?.ToString("d") ?? "-")
            </MudText>
        </div>
        break;

    case ArticleViewMode.Detail when Detail is not null:
        <SeoHead Seo="Detail.Seo" Title="@Detail.Title" />
        <article>
            @if (string.IsNullOrEmpty(Detail.PreRenderedLiquidHtml))
            {
                <MudText Typo="Typo.h3">@Detail.Title</MudText>
                <MudText Typo="Typo.subtitle1" Class="mb-4">By @Detail.Author</MudText>
                @((MarkupString)Detail.ContentHtml)
            }
            else
            {
                @if (ShowGalleryCarousel)
                {
                    <PostGalleryCarousel ImageUrls="GalleryImageUrls" AltText="@Detail.Title" />
                }
                @((MarkupString)Detail.PreRenderedLiquidHtml)
            }

            @if (Detail.Multimedia.Any(m => m.MediaType is MediaType.Video or MediaType.Audio))
            {
                <div class="d-flex flex-column gap-2 mt-4">
                    @foreach (var media in Detail.Multimedia.Where(m => m.MediaType is MediaType.Video or MediaType.Audio))
                    {
                        @if (media.MediaType == MediaType.Video)
                        {
                            <video controls src="@media.FileUrl" style="max-width:100%"></video>
                        }
                        else
                        {
                            <audio controls src="@media.FileUrl"></audio>
                        }
                    }
                </div>
            }
        </article>
        break;
}
```

Note: `enum ArticleViewMode` already lives in `PostViewer.razor.cs` today (Step 1 above), not in this markup file — this step's `@using MSG.BlazorApp.Domain.Enums` line is the only thing the `.razor` file needs for its own type references (`MediaType`).

- [ ] **Step 3: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: builds with no errors.

- [ ] **Step 4: Commit**

```bash
git add src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PostViewer.razor.cs
git commit -m "feat: fix duplicate title/author on post detail, wire gallery carousel, redesign list card"
```

---

### Task 5: Stylesheet + `<HeadContent>` wiring

**Files:**
- Create: `src/MSG.BlazorApp.Web/wwwroot/css/posts-public.css`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostList.razor`
- Modify: `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostDetail.razor`

**Interfaces:**
- Consumes: CSS class hooks from Task 2 (`post-detail*`) and Task 4 (`post-card*`, `post-gallery-carousel`).

- [ ] **Step 1: Create the stylesheet**

```css
/* src/MSG.BlazorApp.Web/wwwroot/css/posts-public.css */

.post-card {
    display: flex;
    flex-direction: column;
    height: 100%;
    border-radius: var(--mud-default-borderradius);
    overflow: hidden;
    background-color: var(--mud-palette-surface);
    box-shadow: var(--mud-elevation-1);
    transition: box-shadow 0.2s ease, transform 0.2s ease;
}

.post-card:hover {
    box-shadow: var(--mud-elevation-4);
    transform: translateY(-2px);
}

.post-card__media {
    position: relative;
    width: 100%;
    aspect-ratio: 16 / 9;
    background-color: var(--mud-palette-background);
    overflow: hidden;
}

.post-card__media img {
    width: 100%;
    height: 100%;
    object-fit: cover;
    display: block;
}

.post-card__body {
    display: flex;
    flex-direction: column;
    gap: 0.5rem;
    flex: 1;
}

.post-card__title {
    margin: 0;
}

.post-card__description {
    color: var(--mud-palette-text-secondary);
    display: -webkit-box;
    -webkit-line-clamp: 3;
    -webkit-box-orient: vertical;
    overflow: hidden;
    flex: 1;
}

.post-card__meta {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    margin-top: auto;
    flex-wrap: wrap;
}

.post-detail {
    max-width: 70ch;
    margin: 0 auto;
}

.post-detail__title {
    margin: 0 0 0.5rem;
    font-size: 1.75rem;
    font-weight: 700;
    color: var(--mud-palette-text-primary);
}

.post-detail__meta {
    display: flex;
    gap: 1rem;
    flex-wrap: wrap;
    margin-bottom: 1.5rem;
    color: var(--mud-palette-text-secondary);
    font-size: 0.875rem;
}

.post-detail__hero-figure {
    margin: 0 0 1.5rem;
}

.post-detail__hero {
    width: 100%;
    max-height: 420px;
    object-fit: cover;
    border-radius: var(--mud-default-borderradius);
    display: block;
}

.post-detail__hero-caption {
    margin-top: 0.5rem;
    color: var(--mud-palette-text-secondary);
    font-size: 0.875rem;
    text-align: center;
}

.post-detail__content {
    color: var(--mud-palette-text-primary);
    line-height: 1.7;
}

.post-gallery-carousel {
    margin-bottom: 1.5rem;
    border-radius: var(--mud-default-borderradius);
    overflow: hidden;
}

@media (max-width: 600px) {
    .post-detail__title {
        font-size: 1.375rem;
    }
}
```

- [ ] **Step 2: Link the stylesheet on the list page**

In `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostList.razor`, add a `<HeadContent>` block right after the `@inject` line:

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostList.razor *@
@page "/posts"
@page "/"
@layout PublicLayout
@using MSG.BlazorApp.Contracts.Posts
@inject IStringLocalizer<SharedResource> L

<HeadContent>
    <link rel="stylesheet" href="/css/posts-public.css" />
</HeadContent>

<AppPageTitle Title="@L["Posts.PublicListTitle"]" />
```

(everything below `<AppPageTitle .../>` in the existing file is unchanged)

- [ ] **Step 3: Link the stylesheet on the detail page**

In `src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostDetail.razor`, add the same block:

```razor
@* src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostDetail.razor *@
@page "/posts/{SeoUrl}"
@layout PublicLayout
@inject IStringLocalizer<SharedResource> L

<HeadContent>
    <link rel="stylesheet" href="/css/posts-public.css" />
</HeadContent>

@if (_notFound)
```

(everything below `@if (_notFound)` in the existing file is unchanged)

- [ ] **Step 4: Build**

Run: `dotnet build MSG.BlazorApp.slnx`
Expected: builds with no errors.

- [ ] **Step 5: Run the full test suite (final regression check)**

Run: `dotnet test MSG.BlazorApp.slnx`
Expected: all tests pass.

- [ ] **Step 6: Commit**

```bash
git add src/MSG.BlazorApp.Web/wwwroot/css/posts-public.css src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostList.razor src/MSG.BlazorApp.Web/Components/Pages/Features/Posts/PublicPostDetail.razor
git commit -m "feat: add posts-public.css and link it on the public Posts pages"
```

---

### Task 6: Manual verification

**Files:** none (verification only)

- [ ] **Step 1: Run the app**

Run: `dotnet run --project src/MSG.BlazorApp.Web`

- [ ] **Step 2: Verify `/posts` in a browser**

Check: cards render at a uniform height regardless of description length, hover shows elevation, image area keeps a consistent aspect ratio (including for posts with no featured image — empty space, not a layout jump).

- [ ] **Step 3: Verify a `default`-templated post's detail page**

(Use `PostEditor` to set `SelectedTemplateId` to `default` on a post with at least one image, if none currently has it set.)
Check via view-source: exactly one `<h1>`, one `<time datetime="...">` with a real ISO timestamp, one hero image inside a `<figure>`, and a `<script type="application/ld+json">` block that is valid JSON (paste into a JSON validator or `python -m json.tool`) containing `@type: BlogPosting`, the right `headline`/`author`/`datePublished`, and an absolute `image` URL. Confirm `SeoHead`'s existing `<head>` tags (meta description, canonical, OG) are still present and unaffected.

- [ ] **Step 4: Verify a `post-with-gallery`-templated post's detail page**

(Set `SelectedTemplateId` to `post-with-gallery` on a post with 2+ images.)
Check: the carousel renders with working arrows/bullets, no duplicate title/author, no leftover static image grid below the carousel, JSON-LD script present and valid same as Step 3.

- [ ] **Step 5: Verify the admin preview pane is unaffected**

In `PostEditor`, select each template and click "Refresh preview" — confirm the preview pane still shows the full rendered article (title, meta, content) exactly as before, since `PostViewer`'s Blazor-side title/author suppression only affects the *public* page, not the raw Liquid output the preview pane displays directly.

- [ ] **Step 6: Stop the app**

No further action if everything looks correct — this task has no commit (verification-only).
