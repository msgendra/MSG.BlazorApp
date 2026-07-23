using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Features.LinkedIn;

public class LinkedInPostService : ILinkedInPostService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ILinkedInConnectionService _connectionService;
    private readonly ILinkedInApiClient _apiClient;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<LinkedInPostService> _logger;

    public LinkedInPostService(
        IDbContextFactory<AppDbContext> dbFactory,
        ILinkedInConnectionService connectionService,
        ILinkedInApiClient apiClient,
        IWebHostEnvironment environment,
        ILogger<LinkedInPostService> logger)
    {
        _dbFactory = dbFactory;
        _connectionService = connectionService;
        _apiClient = apiClient;
        _environment = environment;
        _logger = logger;
    }

    public async Task<ServiceResult<List<LinkedInPostDto>>> PublishAsync(CreateLinkedInPostRequest request, CancellationToken ct = default)
    {
        var results = new List<LinkedInPostDto>();

        foreach (var connectionId in request.ConnectionIds)
        {
            results.Add(await PublishToConnectionAsync(connectionId, request, ct));
        }

        return ServiceResult<List<LinkedInPostDto>>.Ok(results);
    }

    private async Task<LinkedInPostDto> PublishToConnectionAsync(int connectionId, CreateLinkedInPostRequest request, CancellationToken ct)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);

            var credentialsResult = await _connectionService.GetActiveCredentialsAsync(connectionId, ct);
            if (!credentialsResult.Success)
            {
                return await SaveResultAsync(db, new LinkedInPost
                {
                    LinkedInConnectionId = connectionId,
                    Commentary = request.Commentary,
                    ArticleUrl = request.ArticleUrl,
                    Status = LinkedInPostStatus.Failed,
                    ErrorMessage = credentialsResult.Message,
                    PublishedAt = DateTimeOffset.UtcNow
                }, ct);
            }

            var credentials = credentialsResult.Data!;
            string? imageUrn = null;
            string? savedImagePath = null;

            try
            {
                if (request.ImageBytes is { Length: > 0 })
                {
                    var uploadTarget = await _apiClient.InitializeImageUploadAsync(credentials.AccessToken, credentials.AuthorUrn, ct);
                    await _apiClient.UploadImageBinaryAsync(uploadTarget.UploadUrl, credentials.AccessToken, request.ImageBytes, ct);
                    imageUrn = uploadTarget.ImageUrn;
                    savedImagePath = await SaveLocalImageCopyAsync(request.ImageBytes, request.ImageFileName, ct);
                }

                var payload = new LinkedInCreatePostPayload(
                    credentials.AuthorUrn,
                    request.Commentary,
                    imageUrn is null ? request.ArticleUrl : null,
                    imageUrn);

                var postUrn = await _apiClient.CreatePostAsync(credentials.AccessToken, payload, ct);

                return await SaveResultAsync(db, new LinkedInPost
                {
                    LinkedInConnectionId = connectionId,
                    Commentary = request.Commentary,
                    ArticleUrl = imageUrn is null ? request.ArticleUrl : null,
                    ImagePath = savedImagePath,
                    LinkedInPostUrn = postUrn,
                    Status = LinkedInPostStatus.Published,
                    PublishedAt = DateTimeOffset.UtcNow
                }, ct);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to publish LinkedIn post for connection {ConnectionId}.", connectionId);

                return await SaveResultAsync(db, new LinkedInPost
                {
                    LinkedInConnectionId = connectionId,
                    Commentary = request.Commentary,
                    ArticleUrl = request.ArticleUrl,
                    ImagePath = savedImagePath,
                    Status = LinkedInPostStatus.Failed,
                    ErrorMessage = ex.Message,
                    PublishedAt = DateTimeOffset.UtcNow
                }, ct);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected failure publishing LinkedIn post for connection {ConnectionId}; could not persist a history row.", connectionId);
            return new LinkedInPostDto
            {
                LinkedInConnectionId = connectionId,
                Commentary = request.Commentary,
                ArticleUrl = request.ArticleUrl,
                Status = LinkedInPostStatus.Failed.ToString(),
                ErrorMessage = ex.Message,
                PublishedAt = DateTimeOffset.UtcNow
            };
        }
    }

    private async Task<LinkedInPostDto> SaveResultAsync(AppDbContext db, LinkedInPost post, CancellationToken ct)
    {
        db.LinkedInPosts.Add(post);
        await db.SaveChangesAsync(ct);

        var connection = await db.LinkedInConnections.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == post.LinkedInConnectionId, ct);

        return MapToDto(post, connection?.DisplayName ?? string.Empty);
    }

    private async Task<string> SaveLocalImageCopyAsync(byte[] imageBytes, string? fileName, CancellationToken ct)
    {
        var safeFileName = string.IsNullOrWhiteSpace(fileName) ? "image.jpg" : Path.GetFileName(fileName);
        var relativeDir = Path.Combine("uploads", "LinkedIn", Guid.NewGuid().ToString("N"));
        var absoluteDir = Path.Combine(_environment.WebRootPath, relativeDir);
        Directory.CreateDirectory(absoluteDir);
        var absolutePath = Path.Combine(absoluteDir, safeFileName);
        await File.WriteAllBytesAsync(absolutePath, imageBytes, ct);
        return $"/{relativeDir.Replace('\\', '/')}/{safeFileName}";
    }

    public async Task<ServiceResult<PagedResult<LinkedInPostDto>>> GetPagedAsync(PagedLinkedInPostRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.LinkedInPosts.AsNoTracking().Include(p => p.LinkedInConnection).AsQueryable();

            query = request.SortLabel switch
            {
                "PublishedAt" when request.SortAscending => query.OrderBy(x => x.PublishedAt),
                _ => query.OrderByDescending(x => x.PublishedAt)
            };

            var totalCount = await query.CountAsync(ct);
            var items = await query
                .Skip(request.Page * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync(ct);

            var dtos = items.Select(p => MapToDto(p, p.LinkedInConnection.DisplayName)).ToList();

            return ServiceResult<PagedResult<LinkedInPostDto>>.Ok(new PagedResult<LinkedInPostDto>
            {
                Items = dtos,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<LinkedInPostDto>>(_logger, ex, nameof(GetPagedAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(int postId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var post = await db.LinkedInPosts.FirstOrDefaultAsync(p => p.Id == postId, ct);
            if (post is null)
                return ServiceResult.Fail("Post not found.");

            if (!string.IsNullOrEmpty(post.LinkedInPostUrn))
            {
                var credentialsResult = await _connectionService.GetActiveCredentialsAsync(post.LinkedInConnectionId, ct);
                if (!credentialsResult.Success)
                    return ServiceResult.Fail(credentialsResult.Message ?? "This LinkedIn connection needs to be reconnected before the post can be deleted.");

                try
                {
                    await _apiClient.DeletePostAsync(credentialsResult.Data!.AccessToken, post.LinkedInPostUrn, ct);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to delete LinkedIn post {PostId} (urn {PostUrn}).", postId, post.LinkedInPostUrn);
                    return ServiceResult.Fail("Failed to delete the post on LinkedIn. Please try again.");
                }
            }

            db.LinkedInPosts.Remove(post);
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    private static LinkedInPostDto MapToDto(LinkedInPost post, string connectionDisplayName) => new()
    {
        Id = post.Id,
        LinkedInConnectionId = post.LinkedInConnectionId,
        ConnectionDisplayName = connectionDisplayName,
        Commentary = post.Commentary,
        ArticleUrl = post.ArticleUrl,
        ImagePath = post.ImagePath,
        LinkedInPostUrn = post.LinkedInPostUrn,
        LinkedInPostUrl = post.LinkedInPostUrn is null ? string.Empty : $"https://www.linkedin.com/feed/update/{post.LinkedInPostUrn}",
        Status = post.Status.ToString(),
        ErrorMessage = post.ErrorMessage,
        PublishedAt = post.PublishedAt
    };
}
