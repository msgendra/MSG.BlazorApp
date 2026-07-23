using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Tests.Features.LinkedIn;

public class LinkedInPostServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly Mock<ILinkedInConnectionService> _connectionService;
    private readonly Mock<ILinkedInApiClient> _apiClient;
    private readonly LinkedInPostService _sut;
    private readonly string _webRootPath;

    public LinkedInPostServiceTests()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(s => s.UserId).Returns("test-user-id");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options, currentUser.Object);
        _connectionService = new Mock<ILinkedInConnectionService>();
        _apiClient = new Mock<ILinkedInApiClient>();

        _webRootPath = Path.Combine(Path.GetTempPath(), "linkedin-post-service-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_webRootPath);
        var environment = new Mock<IWebHostEnvironment>();
        environment.Setup(e => e.WebRootPath).Returns(_webRootPath);

        _sut = new LinkedInPostService(
            new TestDbContextFactory(options, currentUser.Object),
            _connectionService.Object,
            _apiClient.Object,
            environment.Object,
            NullLogger<LinkedInPostService>.Instance);
    }

    public void Dispose()
    {
        _db.Dispose();
        if (Directory.Exists(_webRootPath)) Directory.Delete(_webRootPath, recursive: true);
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
    public async Task PublishAsync_Success_PersistsPublishedRowWithUrn()
    {
        _connectionService.Setup(s => s.GetActiveCredentialsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInConnectionCredentials>.Ok(
                new LinkedInConnectionCredentials("access-token", "urn:li:person:abc123")));
        _apiClient.Setup(c => c.CreatePostAsync("access-token", It.IsAny<LinkedInCreatePostPayload>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("urn:li:share:999");

        var request = new CreateLinkedInPostRequest { Commentary = "Hello LinkedIn", ConnectionIds = [1] };
        var result = await _sut.PublishAsync(request);

        result.Success.Should().BeTrue();
        result.Data!.Should().ContainSingle();
        result.Data![0].Status.Should().Be("Published");
        result.Data![0].LinkedInPostUrl.Should().Be("https://www.linkedin.com/feed/update/urn:li:share:999");

        var saved = await _db.LinkedInPosts.AsNoTracking().FirstAsync();
        saved.Status.Should().Be(LinkedInPostStatus.Published);
        saved.LinkedInPostUrn.Should().Be("urn:li:share:999");
    }

    [Fact]
    public async Task PublishAsync_OneConnectionInactive_PersistsFailedRowAndContinuesBatch()
    {
        _connectionService.Setup(s => s.GetActiveCredentialsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInConnectionCredentials>.Fail("This LinkedIn connection needs to be reconnected."));
        _connectionService.Setup(s => s.GetActiveCredentialsAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInConnectionCredentials>.Ok(
                new LinkedInConnectionCredentials("access-token", "urn:li:organization:1")));
        _apiClient.Setup(c => c.CreatePostAsync("access-token", It.IsAny<LinkedInCreatePostPayload>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("urn:li:share:888");

        var request = new CreateLinkedInPostRequest { Commentary = "Hello LinkedIn", ConnectionIds = [1, 2] };
        var result = await _sut.PublishAsync(request);

        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(2);
        result.Data![0].Status.Should().Be("Failed");
        result.Data![1].Status.Should().Be("Published");

        var savedPosts = await _db.LinkedInPosts.AsNoTracking().ToListAsync();
        savedPosts.Should().HaveCount(2);
    }

    [Fact]
    public async Task PublishAsync_ApiClientThrows_PersistsFailedRowWithErrorMessage()
    {
        _connectionService.Setup(s => s.GetActiveCredentialsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInConnectionCredentials>.Ok(
                new LinkedInConnectionCredentials("access-token", "urn:li:person:abc123")));
        _apiClient.Setup(c => c.CreatePostAsync("access-token", It.IsAny<LinkedInCreatePostPayload>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new LinkedInApiException("LinkedIn create post failed with status 500."));

        var request = new CreateLinkedInPostRequest { Commentary = "Hello LinkedIn", ConnectionIds = [1] };
        var result = await _sut.PublishAsync(request);

        result.Data![0].Status.Should().Be("Failed");
        result.Data![0].ErrorMessage.Should().Contain("500");
    }

    [Fact]
    public async Task GetPagedAsync_ReturnsPagedResultsOrderedByPublishedAtDescending()
    {
        var connection = new LinkedInConnection
        {
            ConnectionType = LinkedInConnectionType.Personal,
            AuthorUrn = "urn:li:person:abc123",
            DisplayName = "Test Member",
            AccessTokenProtected = "irrelevant",
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(60),
            Scopes = "openid profile w_member_social"
        };
        _db.LinkedInConnections.Add(connection);
        await _db.SaveChangesAsync();

        _db.LinkedInPosts.Add(new LinkedInPost { LinkedInConnectionId = connection.Id, Commentary = "First", Status = LinkedInPostStatus.Published, PublishedAt = DateTimeOffset.UtcNow.AddHours(-2) });
        _db.LinkedInPosts.Add(new LinkedInPost { LinkedInConnectionId = connection.Id, Commentary = "Second", Status = LinkedInPostStatus.Published, PublishedAt = DateTimeOffset.UtcNow.AddHours(-1) });
        await _db.SaveChangesAsync();

        var result = await _sut.GetPagedAsync(new PagedLinkedInPostRequest { Page = 0, PageSize = 25 });

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(2);
        result.Data.Items[0].Commentary.Should().Be("Second");
        result.Data.Items[0].ConnectionDisplayName.Should().Be("Test Member");
    }

    // Added beyond the brief's verbatim tests: the brief's four tests never set ImageBytes,
    // so the local-image-save code path (real file write under WebRootPath) was never exercised
    // even though the constructor already wires up a real temp WebRootPath for exactly this purpose.
    [Fact]
    public async Task PublishAsync_WithImageBytes_SavesLocalImageCopyToDiskAndReturnsWebPath()
    {
        var imageBytes = new byte[] { 1, 2, 3, 4, 5 };

        _connectionService.Setup(s => s.GetActiveCredentialsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInConnectionCredentials>.Ok(
                new LinkedInConnectionCredentials("access-token", "urn:li:person:abc123")));
        _apiClient.Setup(c => c.InitializeImageUploadAsync("access-token", "urn:li:person:abc123", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkedInImageUploadTarget("https://upload.example.com/target", "urn:li:image:xyz"));
        _apiClient.Setup(c => c.UploadImageBinaryAsync("https://upload.example.com/target", "access-token", imageBytes, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _apiClient.Setup(c => c.CreatePostAsync("access-token", It.IsAny<LinkedInCreatePostPayload>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("urn:li:share:777");

        var request = new CreateLinkedInPostRequest
        {
            Commentary = "Hello with image",
            ConnectionIds = [1],
            ImageBytes = imageBytes,
            ImageFileName = "photo.jpg"
        };

        var result = await _sut.PublishAsync(request);

        result.Success.Should().BeTrue();
        result.Data![0].Status.Should().Be("Published");
        result.Data![0].ImagePath.Should().NotBeNullOrEmpty();
        result.Data![0].ImagePath.Should().StartWith("/uploads/LinkedIn/");
        result.Data![0].ImagePath.Should().EndWith("/photo.jpg");

        var relativePath = result.Data![0].ImagePath!.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var absolutePath = Path.Combine(_webRootPath, relativePath);
        File.Exists(absolutePath).Should().BeTrue();
        var bytesOnDisk = await File.ReadAllBytesAsync(absolutePath);
        bytesOnDisk.Should().BeEquivalentTo(imageBytes);

        _apiClient.Verify(c => c.InitializeImageUploadAsync("access-token", "urn:li:person:abc123", It.IsAny<CancellationToken>()), Times.Once);
        _apiClient.Verify(c => c.UploadImageBinaryAsync("https://upload.example.com/target", "access-token", imageBytes, It.IsAny<CancellationToken>()), Times.Once);
    }

    private async Task<(int ConnectionId, int PostId)> SeedPostAsync(LinkedInPostStatus status, string? postUrn)
    {
        var connection = new LinkedInConnection
        {
            ConnectionType = LinkedInConnectionType.Personal,
            AuthorUrn = "urn:li:person:abc123",
            DisplayName = "Test Member",
            AccessTokenProtected = "irrelevant",
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(60),
            Scopes = "openid profile w_member_social"
        };
        _db.LinkedInConnections.Add(connection);
        await _db.SaveChangesAsync();

        var post = new LinkedInPost
        {
            LinkedInConnectionId = connection.Id,
            Commentary = "Hello LinkedIn",
            LinkedInPostUrn = postUrn,
            Status = status,
            PublishedAt = DateTimeOffset.UtcNow
        };
        _db.LinkedInPosts.Add(post);
        await _db.SaveChangesAsync();

        return (connection.Id, post.Id);
    }

    [Fact]
    public async Task DeleteAsync_PostNotFound_ReturnsFailure()
    {
        var result = await _sut.DeleteAsync(999);

        result.Success.Should().BeFalse();
        _apiClient.Verify(c => c.DeletePostAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_PublishedPostWithUrn_CallsApiAndRemovesLocalRow()
    {
        var (connectionId, postId) = await SeedPostAsync(LinkedInPostStatus.Published, "urn:li:share:999");
        _connectionService.Setup(s => s.GetActiveCredentialsAsync(connectionId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInConnectionCredentials>.Ok(
                new LinkedInConnectionCredentials("access-token", "urn:li:person:abc123")));
        _apiClient.Setup(c => c.DeletePostAsync("access-token", "urn:li:share:999", It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _sut.DeleteAsync(postId);

        result.Success.Should().BeTrue();
        _apiClient.Verify(c => c.DeletePostAsync("access-token", "urn:li:share:999", It.IsAny<CancellationToken>()), Times.Once);
        var remaining = await _db.LinkedInPosts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == postId);
        remaining.Should().BeNull();
    }

    [Fact]
    public async Task DeleteAsync_FailedPostWithNoUrn_RemovesLocalRowWithoutCallingApi()
    {
        var (_, postId) = await SeedPostAsync(LinkedInPostStatus.Failed, postUrn: null);

        var result = await _sut.DeleteAsync(postId);

        result.Success.Should().BeTrue();
        _apiClient.Verify(c => c.DeletePostAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        var remaining = await _db.LinkedInPosts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == postId);
        remaining.Should().BeNull();
    }

    [Fact]
    public async Task DeleteAsync_ConnectionInactive_ReturnsFailureAndKeepsLocalRow()
    {
        var (connectionId, postId) = await SeedPostAsync(LinkedInPostStatus.Published, "urn:li:share:999");
        _connectionService.Setup(s => s.GetActiveCredentialsAsync(connectionId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInConnectionCredentials>.Fail("This LinkedIn connection needs to be reconnected."));

        var result = await _sut.DeleteAsync(postId);

        result.Success.Should().BeFalse();
        _apiClient.Verify(c => c.DeletePostAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        var remaining = await _db.LinkedInPosts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == postId);
        remaining.Should().NotBeNull();
    }

    [Fact]
    public async Task DeleteAsync_ApiThrows_ReturnsFailureAndKeepsLocalRow()
    {
        var (connectionId, postId) = await SeedPostAsync(LinkedInPostStatus.Published, "urn:li:share:999");
        _connectionService.Setup(s => s.GetActiveCredentialsAsync(connectionId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MSG.BlazorApp.Contracts.Common.ServiceResult<LinkedInConnectionCredentials>.Ok(
                new LinkedInConnectionCredentials("access-token", "urn:li:person:abc123")));
        _apiClient.Setup(c => c.DeletePostAsync("access-token", "urn:li:share:999", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new LinkedInApiException("LinkedIn delete post failed with status 500."));

        var result = await _sut.DeleteAsync(postId);

        result.Success.Should().BeFalse();
        var remaining = await _db.LinkedInPosts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == postId);
        remaining.Should().NotBeNull();
    }

    [Fact]
    public async Task PublishAsync_ConnectionServiceThrows_ReturnsFailedDtoWithoutThrowing()
    {
        _connectionService.Setup(s => s.GetActiveCredentialsAsync(1, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Simulated unexpected failure."));

        var request = new CreateLinkedInPostRequest { Commentary = "Hello LinkedIn", ConnectionIds = [1] };

        var result = await _sut.PublishAsync(request);

        result.Success.Should().BeTrue();
        result.Data!.Should().ContainSingle();
        result.Data![0].Status.Should().Be("Failed");
        result.Data![0].ErrorMessage.Should().Contain("Simulated unexpected failure");
    }
}
