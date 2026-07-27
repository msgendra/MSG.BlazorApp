using System.Globalization;
using FluentAssertions;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Moq;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Infrastructure.Features.Posts;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostTemplateRendererTests : IDisposable
{
    private readonly string _tempDir;
    private readonly Mock<IStringLocalizer<SharedResource>> _localizer = new();

    public PostTemplateRendererTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDir);

        // Mirrors the real resx values so tests can prove the renderer actually swaps
        // CultureInfo.CurrentUICulture to the post's own language before this indexer runs,
        // rather than just trusting whatever the ambient test-runner culture happens to be.
        _localizer.Setup(l => l["Posts.TemplatePublishedOn"]).Returns(() => new LocalizedString(
            "Posts.TemplatePublishedOn", CultureInfo.CurrentUICulture.Name == "en-US" ? "Published on" : "Publicado el"));
        _localizer.Setup(l => l["Posts.TemplateBy"]).Returns(() => new LocalizedString(
            "Posts.TemplateBy", CultureInfo.CurrentUICulture.Name == "en-US" ? "By" : "Por"));
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private PostTemplateRenderer CreateSut(string appBaseUrl = "https://example.com") =>
        new(
            Options.Create(new PostTemplateSettings { TemplatesPath = _tempDir }),
            Options.Create(new EmailSettings { AppBaseUrl = appBaseUrl }),
            _localizer.Object);

    private static PostDetailDto MakePost() => new()
    {
        Title = "My Title",
        Author = "Ana",
        ContentHtml = "<p>Body</p>",
        CreatedAt = new DateTime(2026, 3, 15, 0, 0, 0, DateTimeKind.Utc),
        Multimedia =
        [
            new PostMultimediaDto { Name = "Cover", FileUrl = "/uploads/Posts/a.jpg", MediaType = MSG.BlazorApp.Domain.Enums.MediaType.Image }
        ]
    };

    [Fact]
    public void GetAvailableTemplateIds_ListsLiquidFilesWithoutExtension()
    {
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"), "{{ post.title }}");
        File.WriteAllText(Path.Combine(_tempDir, "gallery.liquid"), "{{ post.title }}");

        var ids = CreateSut().GetAvailableTemplateIds();

        ids.Should().BeEquivalentTo(["default", "gallery"]);
    }

    [Fact]
    public async Task RenderAsync_RendersTitleAndAuthor()
    {
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"),
            "<h1>{{ post.title }}</h1><p>By {{ post.author }}</p>");

        var result = await CreateSut().RenderAsync("default", MakePost(), CancellationToken.None);

        result.Should().Contain("My Title");
        result.Should().Contain("By Ana");
    }

    [Fact]
    public async Task RenderAsync_RendersMultimediaLoop()
    {
        File.WriteAllText(Path.Combine(_tempDir, "gallery.liquid"),
            "{% for item in post.multimedia %}<img src=\"{{ item.url }}\" />{% endfor %}");

        var result = await CreateSut().RenderAsync("gallery", MakePost(), CancellationToken.None);

        result.Should().Contain("/uploads/Posts/a.jpg");
    }

    [Fact]
    public async Task RenderAsync_RendersCreatedAtAndContentHtml()
    {
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"),
            "<span>{{ post.created_at | date: \"%B %d, %Y\" }}</span>{{ post.content_html }}");

        var post = new PostDetailDto
        {
            Title = "My Title",
            Author = "Ana",
            ContentHtml = "<p>Body</p>",
            CreatedAt = new DateTime(2026, 3, 15, 0, 0, 0, DateTimeKind.Utc),
            Language = "en-US"
        };

        var result = await CreateSut().RenderAsync("default", post, CancellationToken.None);

        result.Should().Contain("March 15, 2026");
        result.Should().Contain("Body");
    }

    [Fact]
    public async Task RenderAsync_ContentHtmlWithRawFilter_RendersUnescaped()
    {
        // Fluid HTML-encodes every output value by default (post.content_html is
        // admin-authored trusted HTML, not user input) -- the `raw` filter is the
        // documented way to opt a specific value out of that encoding, matching how
        // the actual default.liquid/post-with-gallery.liquid templates use it.
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"), "{{ post.content_html | raw }}");

        var result = await CreateSut().RenderAsync("default", MakePost(), CancellationToken.None);

        result.Should().Be("<p>Body</p>");
    }

    [Fact]
    public async Task RenderAsync_MainMedia_UsesPrimaryItemNotJustFirst()
    {
        var post = new PostDetailDto
        {
            Title = "My Title",
            Author = "Ana",
            ContentHtml = "<p>Body</p>",
            Multimedia =
            [
                new PostMultimediaDto { Name = "First", FileUrl = "/uploads/Posts/first.jpg", MediaType = MSG.BlazorApp.Domain.Enums.MediaType.Image, IsPrimary = false },
                new PostMultimediaDto { Name = "Favorite", FileUrl = "/uploads/Posts/favorite.jpg", MediaType = MSG.BlazorApp.Domain.Enums.MediaType.Image, IsPrimary = true }
            ]
        };
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"),
            "<img src=\"{{ post.main_media.url }}\" alt=\"{{ post.main_media.title }}\" />");

        var result = await CreateSut().RenderAsync("default", post, CancellationToken.None);

        result.Should().Contain("/uploads/Posts/favorite.jpg");
        result.Should().Contain("Favorite");
        result.Should().NotContain("first.jpg");
    }

    [Fact]
    public async Task RenderAsync_MainMedia_FallsBackToFirstWhenNonePrimary()
    {
        var post = new PostDetailDto
        {
            Title = "My Title",
            Author = "Ana",
            ContentHtml = "<p>Body</p>",
            Multimedia =
            [
                new PostMultimediaDto { Name = "OnlyOne", FileUrl = "/uploads/Posts/only.jpg", MediaType = MSG.BlazorApp.Domain.Enums.MediaType.Image, IsPrimary = false }
            ]
        };
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"),
            "<img src=\"{{ post.main_media.url }}\" />");

        var result = await CreateSut().RenderAsync("default", post, CancellationToken.None);

        result.Should().Contain("/uploads/Posts/only.jpg");
    }

    [Fact]
    public async Task RenderAsync_MainMedia_EmptyWhenNoMultimedia()
    {
        var post = new PostDetailDto
        {
            Title = "My Title",
            Author = "Ana",
            ContentHtml = "<p>Body</p>",
            Multimedia = []
        };
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"),
            "before{% if post.main_media %}<img src=\"{{ post.main_media.url }}\" />{% endif %}after");

        var result = await CreateSut().RenderAsync("default", post, CancellationToken.None);

        result.Should().Be("beforeafter");
    }

    [Fact]
    public async Task RenderAsync_Labels_MatchPostLanguage_Spanish()
    {
        var post = new PostDetailDto { Title = "T", Author = "A", ContentHtml = "<p>x</p>", Language = "es" };
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"),
            "{{ post.labels.published_on }}|{{ post.labels.by }}");

        var result = await CreateSut().RenderAsync("default", post, CancellationToken.None);

        result.Should().Be("Publicado el|Por");
    }

    [Fact]
    public async Task RenderAsync_Labels_MatchPostLanguage_English()
    {
        var post = new PostDetailDto { Title = "T", Author = "A", ContentHtml = "<p>x</p>", Language = "en-US" };
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"),
            "{{ post.labels.published_on }}|{{ post.labels.by }}");

        var result = await CreateSut().RenderAsync("default", post, CancellationToken.None);

        result.Should().Be("Published on|By");
    }

    [Fact]
    public async Task RenderAsync_Labels_FallsBackToDefaultForUnsupportedLanguage()
    {
        // Post.Language is a free-text admin field, not constrained to SupportedCultures.All --
        // an unrecognized value (typo, unsupported language) must degrade to the app default
        // rather than throwing CultureNotFoundException.
        var post = new PostDetailDto { Title = "T", Author = "A", ContentHtml = "<p>x</p>", Language = "not-a-real-culture" };
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"), "{{ post.labels.published_on }}");

        var result = await CreateSut().RenderAsync("default", post, CancellationToken.None);

        result.Should().Be("Publicado el");
    }

    [Fact]
    public async Task RenderAsync_DoesNotLeakCultureChangeToCallingThread()
    {
        var originalCulture = CultureInfo.CurrentUICulture;
        var post = new PostDetailDto { Title = "T", Author = "A", ContentHtml = "<p>x</p>", Language = "en-US" };
        File.WriteAllText(Path.Combine(_tempDir, "default.liquid"), "{{ post.labels.by }}");

        await CreateSut().RenderAsync("default", post, CancellationToken.None);

        CultureInfo.CurrentUICulture.Should().Be(originalCulture);
    }

    [Fact]
    public async Task RenderAsync_TemplateNotFound_Throws()
    {
        var act = async () => await CreateSut().RenderAsync("nonexistent", MakePost(), CancellationToken.None);

        await act.Should().ThrowAsync<FileNotFoundException>();
    }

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
}
