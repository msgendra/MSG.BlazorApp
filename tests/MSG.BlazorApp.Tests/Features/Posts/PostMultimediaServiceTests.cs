using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Entities.Posts;
using MSG.BlazorApp.Domain.Enums;
using MSG.BlazorApp.Infrastructure.Features.Posts;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class PostMultimediaServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly PostMultimediaService _sut;
    private readonly string _webRoot;
    private Guid _postId;

    public PostMultimediaServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);

        _webRoot = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_webRoot);
        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.WebRootPath).Returns(_webRoot);

        _sut = new PostMultimediaService(new TestDbContextFactory(options, currentUser.Object), env.Object, NullLogger<PostMultimediaService>.Instance);

        var post = new Post { Title = "Host Post", SeoUrl = "host-post", Author = "Ana", Language = "es" };
        _db.Posts.Add(post);
        _db.SaveChanges();
        _postId = post.Id;
    }

    public void Dispose()
    {
        _db.Dispose();
        Directory.Delete(_webRoot, recursive: true);
    }

    private sealed class TestDbContextFactory(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService currentUser) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options, currentUser);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default)
            => Task.FromResult(CreateDbContext());
    }

    [Fact]
    public async Task SaveFileAsync_WritesFileUnderPostsFolder()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var result = await _sut.SaveFileAsync(stream, "photo.jpg");

        result.Success.Should().BeTrue();
        result.Data.Should().StartWith("/uploads/Posts/");
        File.Exists(Path.Combine(_webRoot, result.Data!.TrimStart('/'))).Should().BeTrue();
    }

    [Fact]
    public async Task SaveFileAsync_DisallowedExtension_Fails()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var result = await _sut.SaveFileAsync(stream, "payload.html");

        result.Success.Should().BeFalse();
        Directory.Exists(Path.Combine(_webRoot, "uploads", "Posts")).Should().BeFalse();
    }

    [Fact]
    public async Task AddAsync_PersistsMultimedia()
    {
        var result = await _sut.AddAsync(new AddPostMultimediaRequest
        {
            PostId = _postId,
            Name = "Cover",
            FileUrl = "/uploads/Posts/a.jpg",
            MediaType = MediaType.Image,
            IsPrimary = true
        });

        result.Success.Should().BeTrue();
        var saved = await _db.PostMultimedia.FirstOrDefaultAsync(x => x.Name == "Cover");
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task SetPrimaryAsync_ClearsSiblings()
    {
        _db.PostMultimedia.AddRange(
            new PostMultimedia { PostId = _postId, Name = "A", FileUrl = "/uploads/Posts/a.jpg", MediaType = MediaType.Image, IsPrimary = true },
            new PostMultimedia { PostId = _postId, Name = "B", FileUrl = "/uploads/Posts/b.jpg", MediaType = MediaType.Image, IsPrimary = false });
        await _db.SaveChangesAsync();
        var target = await _db.PostMultimedia.AsNoTracking().FirstAsync(x => x.Name == "B");

        var result = await _sut.SetPrimaryAsync(target.Id, _postId);

        result.Success.Should().BeTrue();
        var all = await _db.PostMultimedia.AsNoTracking().Where(x => x.PostId == _postId).ToListAsync();
        all.Single(x => x.Name == "A").IsPrimary.Should().BeFalse();
        all.Single(x => x.Name == "B").IsPrimary.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteAsync_RemovesEntity()
    {
        var media = new PostMultimedia { PostId = _postId, Name = "Del", FileUrl = "/uploads/Posts/del.jpg", MediaType = MediaType.Image };
        _db.PostMultimedia.Add(media);
        await _db.SaveChangesAsync();

        var result = await _sut.DeleteAsync(media.Id);

        result.Success.Should().BeTrue();
        (await _db.PostMultimedia.AsNoTracking().AnyAsync(x => x.Id == media.Id)).Should().BeFalse();
    }
}
