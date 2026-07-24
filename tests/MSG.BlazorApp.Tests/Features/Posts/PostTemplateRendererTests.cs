using FluentAssertions;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Infrastructure.Features.Posts;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostTemplateRendererTests : IDisposable
{
    private readonly string _tempDir;

    public PostTemplateRendererTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    private PostTemplateRenderer CreateSut() =>
        new(Options.Create(new PostTemplateSettings { TemplatesPath = _tempDir }));

    private static PostDetailDto MakePost() => new()
    {
        Title = "My Title",
        Author = "Ana",
        ContentHtml = "<p>Body</p>",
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
    public async Task RenderAsync_TemplateNotFound_Throws()
    {
        var act = async () => await CreateSut().RenderAsync("nonexistent", MakePost(), CancellationToken.None);

        await act.Should().ThrowAsync<FileNotFoundException>();
    }
}
