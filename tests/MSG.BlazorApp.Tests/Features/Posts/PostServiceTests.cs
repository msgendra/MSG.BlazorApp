using FluentAssertions;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Entities.Posts;
using MSG.BlazorApp.Domain.Enums;
using MSG.BlazorApp.Infrastructure.Features.Posts;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly PostService _sut;
    private readonly Mock<ICurrentUserService> _currentUser;
    private readonly Mock<IPostTemplateRenderer> _renderer;
    private readonly Mock<IOutputCacheStore> _cacheStore;

    public PostServiceTests()
    {
        _currentUser = new Mock<ICurrentUserService>();
        _currentUser.Setup(s => s.UserId).Returns("test-user-id");
        _currentUser.Setup(s => s.HasPermission(It.IsAny<string>())).Returns(true);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, _currentUser.Object);
        _renderer = new Mock<IPostTemplateRenderer>();
        _renderer.Setup(r => r.RenderAsync(It.IsAny<string>(), It.IsAny<PostDetailDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string templateId, PostDetailDto post, CancellationToken _) => $"<rendered:{templateId}>{post.Title}</rendered>");
        _cacheStore = new Mock<IOutputCacheStore>();

        _sut = new PostService(new TestDbContextFactory(options, _currentUser.Object), _currentUser.Object, _renderer.Object, _cacheStore.Object, NullLogger<PostService>.Instance);
    }

    public void Dispose() => _db.Dispose();

    private sealed class TestDbContextFactory(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService currentUser) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options, currentUser);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default)
            => Task.FromResult(CreateDbContext());
    }

    private async Task SeedPostAsync(params Post[] posts)
    {
        _db.Posts.AddRange(posts);
        await _db.SaveChangesAsync();
    }

    private static Post MakePost(string title, string seoUrl) => new()
    {
        Title = title,
        SeoUrl = seoUrl,
        ShortDescription = "Summary",
        ContentHtml = "<p>Body</p>",
        Author = "Ana",
        Language = "es",
        Status = PostStatus.Published
    };

    [Fact]
    public async Task GetPagedAsync_ReturnsPaged()
    {
        await SeedPostAsync(MakePost("Alpha", "alpha"), MakePost("Beta", "beta"), MakePost("Gamma", "gamma"));

        var result = await _sut.GetPagedAsync(new PagedPostRequest { Page = 0, PageSize = 2 });

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(3);
        result.Data.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetPagedAsync_FiltersByTitle()
    {
        await SeedPostAsync(MakePost("Widget Pro", "widget-pro"), MakePost("Other", "other"));

        var result = await _sut.GetPagedAsync(new PagedPostRequest { Page = 0, PageSize = 25, Search = "widget" });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Title == "Widget Pro");
    }

    [Fact]
    public async Task GetPagedAsync_ProjectsFeaturedImageFromPrimaryMultimedia()
    {
        var post = MakePost("Img Post", "img-post");
        await SeedPostAsync(post);
        _db.PostMultimedia.AddRange(
            new PostMultimedia { PostId = post.Id, Name = "A", FileUrl = "/uploads/Posts/a.jpg", MediaType = MediaType.Image, DisplayOrder = 1, IsPrimary = false },
            new PostMultimedia { PostId = post.Id, Name = "B", FileUrl = "/uploads/Posts/b.jpg", MediaType = MediaType.Image, DisplayOrder = 0, IsPrimary = true });
        await _db.SaveChangesAsync();

        var result = await _sut.GetPagedAsync(new PagedPostRequest { Page = 0, PageSize = 25 });

        result.Data!.Items.Single().FeaturedImage.Should().Be("/uploads/Posts/b.jpg");
    }

    [Fact]
    public async Task GetPagedAsync_ActiveOnly_ExcludesDraftAndArchivedPosts()
    {
        await SeedPostAsync(
            MakePost("Published Post", "published-post"),
            new Post { Title = "Draft Post", SeoUrl = "draft-post", ShortDescription = "S", ContentHtml = "<p/>", Author = "A", Language = "en-US", Status = PostStatus.Draft },
            new Post { Title = "Archived Post", SeoUrl = "archived-post", ShortDescription = "S", ContentHtml = "<p/>", Author = "A", Language = "en-US", Status = PostStatus.Archived });

        var result = await _sut.GetPagedAsync(new PagedPostRequest { Page = 0, PageSize = 25, ActiveOnly = true });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Title == "Published Post");
    }

    [Fact]
    public async Task GetPagedAsync_ActiveOnly_ExcludesPostsOutsideValidWindow()
    {
        var now = DateTime.UtcNow;
        await SeedPostAsync(
            MakePost("In Window", "in-window"),
            new Post { Title = "Future", SeoUrl = "future", ShortDescription = "S", ContentHtml = "<p/>", Author = "A", Language = "en-US", Status = PostStatus.Published, ValidFrom = now.AddDays(5) },
            new Post { Title = "Expired", SeoUrl = "expired", ShortDescription = "S", ContentHtml = "<p/>", Author = "A", Language = "en-US", Status = PostStatus.Published, ValidTo = now.AddDays(-5) });

        var result = await _sut.GetPagedAsync(new PagedPostRequest { Page = 0, PageSize = 25, ActiveOnly = true });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Title == "In Window");
    }

    [Fact]
    public async Task GetPagedAsync_ActiveOnlyFalse_StillIncludesDraftPosts()
    {
        await SeedPostAsync(new Post { Title = "Draft Post", SeoUrl = "draft-post-2", ShortDescription = "S", ContentHtml = "<p/>", Author = "A", Language = "en-US", Status = PostStatus.Draft });

        var result = await _sut.GetPagedAsync(new PagedPostRequest { Page = 0, PageSize = 25 });

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().ContainSingle(x => x.Title == "Draft Post");
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsDetailDto()
    {
        var post = MakePost("My Post", "my-post");
        await SeedPostAsync(post);

        var result = await _sut.GetByIdAsync(post.Id);

        result.Success.Should().BeTrue();
        result.Data!.Title.Should().Be("My Post");
        result.Data.ContentHtml.Should().Be("<p>Body</p>");
    }

    [Fact]
    public async Task GetByIdAsync_NotFound_ReturnsFail()
    {
        var result = await _sut.GetByIdAsync(Guid.NewGuid());

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task GetBySeoUrlAsync_ReturnsDetailDto()
    {
        await SeedPostAsync(MakePost("Slug Post", "slug-post"));

        var result = await _sut.GetBySeoUrlAsync("slug-post");

        result.Success.Should().BeTrue();
        result.Data!.SeoUrl.Should().Be("slug-post");
    }

    [Fact]
    public async Task CreateAsync_PersistsEntity()
    {
        var request = new CreatePostRequest
        {
            Title = "New Post",
            SeoUrl = "new-post",
            ShortDescription = "Summary",
            ContentHtml = "<p>Hi</p>",
            Author = "Ana",
            Language = "es"
        };

        var result = await _sut.CreateAsync(request);

        result.Success.Should().BeTrue();
        result.Data!.Title.Should().Be("New Post");
        var saved = await _db.Posts.FirstOrDefaultAsync(x => x.SeoUrl == "new-post");
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task UpdateAsync_MutatesEntity()
    {
        var post = MakePost("Original", "original");
        await SeedPostAsync(post);

        var result = await _sut.UpdateAsync(new UpdatePostRequest
        {
            Id = post.Id,
            Title = "Updated",
            SeoUrl = "original",
            Author = "Ana",
            Language = "es"
        });

        result.Success.Should().BeTrue();
        var updated = await _db.Posts.AsNoTracking().FirstAsync(x => x.Id == post.Id);
        updated.Title.Should().Be("Updated");
    }

    [Fact]
    public async Task CreateAsync_StripsScriptTagsFromContentHtml()
    {
        var request = new CreatePostRequest
        {
            Title = "XSS Attempt",
            SeoUrl = "xss-attempt",
            ShortDescription = "Summary",
            ContentHtml = "<p>Hello</p><script>alert('xss')</script><img src=x onerror=\"alert(1)\">",
            Author = "Ana",
            Language = "es"
        };

        var result = await _sut.CreateAsync(request);

        result.Success.Should().BeTrue();
        var saved = await _db.Posts.AsNoTracking().FirstAsync(x => x.SeoUrl == "xss-attempt");
        saved.ContentHtml.Should().NotContain("<script").And.NotContain("onerror");
        saved.ContentHtml.Should().Contain("<p>Hello</p>");
    }

    [Fact]
    public async Task UpdateAsync_StripsScriptTagsFromContentHtml()
    {
        var post = MakePost("Original", "original-xss");
        await SeedPostAsync(post);

        var result = await _sut.UpdateAsync(new UpdatePostRequest
        {
            Id = post.Id,
            Title = "Original",
            SeoUrl = "original-xss",
            Author = "Ana",
            Language = "es",
            ContentHtml = "<script>alert('xss')</script><p>Safe</p>"
        });

        result.Success.Should().BeTrue();
        var updated = await _db.Posts.AsNoTracking().FirstAsync(x => x.Id == post.Id);
        updated.ContentHtml.Should().NotContain("<script").And.Contain("<p>Safe</p>");
    }

    [Fact]
    public async Task DeleteAsync_SoftDeletes()
    {
        var post = MakePost("ToDelete", "to-delete");
        await SeedPostAsync(post);

        var result = await _sut.DeleteAsync(post.Id);

        result.Success.Should().BeTrue();
        var deleted = await _db.Posts.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == post.Id);
        deleted.Should().NotBeNull();
        deleted!.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task SeoUrlExistsAsync_ReturnsTrueForDuplicate()
    {
        await SeedPostAsync(MakePost("Dup", "duplicate-slug"));

        var exists = await _sut.SeoUrlExistsAsync("duplicate-slug");

        exists.Should().BeTrue();
    }

    [Fact]
    public async Task SeoUrlExistsAsync_ExcludesSelf()
    {
        var post = MakePost("Unique", "unique-slug");
        await SeedPostAsync(post);

        var exists = await _sut.SeoUrlExistsAsync("unique-slug", post.Id);

        exists.Should().BeFalse();
    }

    [Fact]
    public async Task CreateAsync_WithTemplateSelected_PersistsPreRenderedHtml()
    {
        var request = new CreatePostRequest
        {
            Title = "Templated Post",
            SeoUrl = "templated-post",
            Author = "Ana",
            Language = "es",
            SelectedTemplateId = "default"
        };

        var result = await _sut.CreateAsync(request);

        result.Success.Should().BeTrue();
        result.Data!.PreRenderedLiquidHtml.Should().Be("<rendered:default>Templated Post</rendered>");
        _renderer.Verify(r => r.RenderAsync("default", It.IsAny<PostDetailDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WithoutTemplate_LeavesPreRenderedHtmlNull()
    {
        var request = new CreatePostRequest
        {
            Title = "Plain Post",
            SeoUrl = "plain-post",
            Author = "Ana",
            Language = "es"
        };

        var result = await _sut.CreateAsync(request);

        result.Data!.PreRenderedLiquidHtml.Should().BeNull();
        _renderer.Verify(r => r.RenderAsync(It.IsAny<string>(), It.IsAny<PostDetailDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WithTemplateSelected_RendersWithExistingMultimediaIncluded()
    {
        // Regression test for I1: UpdateAsync must load the post WITH its Multimedia
        // collection before rendering, otherwise the template renderer receives an
        // empty gallery even though the post already has media rows in the DB.
        var post = MakePost("With Media", "with-media");
        await SeedPostAsync(post);
        _db.PostMultimedia.Add(new PostMultimedia
        {
            PostId = post.Id,
            Name = "Cover",
            FileUrl = "/uploads/Posts/cover.jpg",
            MediaType = MediaType.Image,
            DisplayOrder = 0,
            IsPrimary = true
        });
        await _db.SaveChangesAsync();

        var result = await _sut.UpdateAsync(new UpdatePostRequest
        {
            Id = post.Id,
            Title = "With Media",
            SeoUrl = "with-media",
            Author = "Ana",
            Language = "es",
            SelectedTemplateId = "default"
        });

        result.Success.Should().BeTrue();
        _renderer.Verify(r => r.RenderAsync(
            "default",
            It.Is<PostDetailDto>(dto => dto.Multimedia.Count == 1 && dto.Multimedia[0].FileUrl == "/uploads/Posts/cover.jpg"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_ClearingTemplate_NullsPreRenderedHtml()
    {
        var post = MakePost("Was Templated", "was-templated");
        post.SelectedTemplateId = "default";
        post.PreRenderedLiquidHtml = "<rendered:default>Was Templated</rendered>";
        await SeedPostAsync(post);

        var result = await _sut.UpdateAsync(new UpdatePostRequest
        {
            Id = post.Id,
            Title = "Was Templated",
            SeoUrl = "was-templated",
            Author = "Ana",
            Language = "es",
            SelectedTemplateId = null
        });

        result.Success.Should().BeTrue();
        var updated = await _db.Posts.AsNoTracking().FirstAsync(x => x.Id == post.Id);
        updated.PreRenderedLiquidHtml.Should().BeNull();
    }

    [Fact]
    public async Task CreateAsync_EvictsPostsCacheTag()
    {
        var request = new CreatePostRequest
        {
            Title = "Cache Evict Post",
            SeoUrl = "cache-evict-post",
            Author = "Ana",
            Language = "es"
        };

        await _sut.CreateAsync(request);

        _cacheStore.Verify(c => c.EvictByTagAsync("public-content", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_EvictsPostsCacheTag()
    {
        var post = MakePost("To Update", "to-update-cache");
        await SeedPostAsync(post);

        await _sut.UpdateAsync(new UpdatePostRequest
        {
            Id = post.Id,
            Title = "Updated",
            SeoUrl = "to-update-cache",
            Author = "Ana",
            Language = "es"
        });

        _cacheStore.Verify(c => c.EvictByTagAsync("public-content", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_EvictsPostsCacheTag()
    {
        var post = MakePost("To Delete", "to-delete-cache");
        await SeedPostAsync(post);

        await _sut.DeleteAsync(post.Id);

        _cacheStore.Verify(c => c.EvictByTagAsync("public-content", It.IsAny<CancellationToken>()), Times.Once);
    }
}
