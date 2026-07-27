using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Entities.Posts;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public class PostService : IPostService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly IPostTemplateRenderer _templateRenderer;
    private readonly IOutputCacheStore _cacheStore;
    private readonly ILogger<PostService> _logger;

    public PostService(
        IDbContextFactory<AppDbContext> dbFactory,
        ICurrentUserService currentUser,
        IPostTemplateRenderer templateRenderer,
        IOutputCacheStore cacheStore,
        ILogger<PostService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _templateRenderer = templateRenderer;
        _cacheStore = cacheStore;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<PostListItemDto>>> GetPagedAsync(
        PagedPostRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.Posts.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Title.ToLower().Contains(search));
            }

            if (request.ActiveOnly)
            {
                var activeNow = DateTime.UtcNow;
                query = query.Where(x => x.Status == PostStatus.Published
                    && (x.ValidFrom == null || x.ValidFrom <= activeNow)
                    && (x.ValidTo == null || x.ValidTo >= activeNow));
            }

            query = request.SortLabel switch
            {
                "Title" => request.SortAscending
                    ? query.OrderBy(x => x.Title)
                    : query.OrderByDescending(x => x.Title),
                "CreatedAt" => request.SortAscending
                    ? query.OrderBy(x => x.CreatedAt)
                    : query.OrderByDescending(x => x.CreatedAt),
                _ => query.OrderByDescending(x => x.CreatedAt)
            };

            var totalCount = await query.CountAsync(ct);
            var now = DateTime.UtcNow;
            var items = await query
                .Skip(request.Page * request.PageSize)
                .Take(request.PageSize)
                .Select(x => new PostListItemDto
                {
                    Id = x.Id,
                    Title = x.Title,
                    SeoUrl = x.SeoUrl,
                    ShortDescription = x.ShortDescription,
                    FeaturedImage = x.Multimedia
                        .OrderByDescending(m => m.IsPrimary)
                        .ThenBy(m => m.DisplayOrder)
                        .Select(m => (string?)m.FileUrl)
                        .FirstOrDefault(),
                    Author = x.Author,
                    Language = x.Language,
                    Status = x.Status,
                    ValidFrom = x.ValidFrom,
                    ValidTo = x.ValidTo,
                    IsCurrentlyActive = x.Status == PostStatus.Published
                        && (x.ValidFrom == null || x.ValidFrom <= now)
                        && (x.ValidTo == null || x.ValidTo >= now),
                    CreatedAt = x.CreatedAt,
                    CreatedBy = x.CreatedBy
                })
                .ToListAsync(ct);

            return ServiceResult<PagedResult<PostListItemDto>>.Ok(new PagedResult<PostListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<PostListItemDto>>(_logger, ex, nameof(GetPagedAsync)); }
    }

    public async Task<ServiceResult<PostDetailDto>> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var post = await db.Posts.AsNoTracking()
                .Include(x => x.Multimedia.OrderBy(m => m.DisplayOrder))
                .FirstOrDefaultAsync(x => x.Id == id, ct);

            if (post is null)
                return ServiceResult<PostDetailDto>.Fail("Post not found.");

            return ServiceResult<PostDetailDto>.Ok(MapToDetailDto(post));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PostDetailDto>(_logger, ex, nameof(GetByIdAsync)); }
    }

    public async Task<ServiceResult<PostDetailDto>> GetBySeoUrlAsync(string seoUrl, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var post = await db.Posts.AsNoTracking()
                .Include(x => x.Multimedia.OrderBy(m => m.DisplayOrder))
                .FirstOrDefaultAsync(x => x.SeoUrl == seoUrl, ct);

            if (post is null)
                return ServiceResult<PostDetailDto>.Fail("Post not found.");

            return ServiceResult<PostDetailDto>.Ok(MapToDetailDto(post));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PostDetailDto>(_logger, ex, nameof(GetBySeoUrlAsync)); }
    }

    public async Task<ServiceResult<PostDetailDto>> CreateAsync(CreatePostRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Posts, AppFeatures.Actions.Add)))
            return ServiceResult<PostDetailDto>.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var post = new Post
            {
                Title = request.Title,
                SeoUrl = request.SeoUrl,
                ShortDescription = request.ShortDescription,
                ContentHtml = PostContentSanitizer.Sanitize(request.ContentHtml),
                Status = request.Status,
                ValidFrom = request.ValidFrom,
                ValidTo = request.ValidTo,
                Author = request.Author,
                Language = request.Language,
                SelectedTemplateId = request.SelectedTemplateId,
                Seo = new()
                {
                    MetaTitle = request.MetaTitle,
                    MetaDescription = request.MetaDescription,
                    MetaKeywords = request.MetaKeywords,
                    CanonicalUrl = request.CanonicalUrl,
                    OgImageUrl = request.OgImageUrl
                }
            };
            db.Posts.Add(post);
            await db.SaveChangesAsync(ct);

            if (!string.IsNullOrEmpty(post.SelectedTemplateId))
            {
                var draftDto = MapToDetailDto(post);
                post.PreRenderedLiquidHtml = await _templateRenderer.RenderAsync(post.SelectedTemplateId, draftDto, ct);
                await db.SaveChangesAsync(ct);
            }

            var created = await db.Posts.AsNoTracking()
                .Include(x => x.Multimedia)
                .FirstAsync(x => x.Id == post.Id, ct);

            await _cacheStore.EvictByTagAsync("public-content", ct);
            return ServiceResult<PostDetailDto>.Ok(MapToDetailDto(created));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PostDetailDto>(_logger, ex, nameof(CreateAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdatePostRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Posts, AppFeatures.Actions.Edit)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var post = await db.Posts
                .Include(x => x.Multimedia)
                .FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (post is null)
                return ServiceResult.Fail("Post not found.");

            post.Title = request.Title;
            post.SeoUrl = request.SeoUrl;
            post.ShortDescription = request.ShortDescription;
            post.ContentHtml = PostContentSanitizer.Sanitize(request.ContentHtml);
            post.Status = request.Status;
            post.ValidFrom = request.ValidFrom;
            post.ValidTo = request.ValidTo;
            post.Author = request.Author;
            post.Language = request.Language;
            post.SelectedTemplateId = request.SelectedTemplateId;
            post.Seo.MetaTitle = request.MetaTitle;
            post.Seo.MetaDescription = request.MetaDescription;
            post.Seo.MetaKeywords = request.MetaKeywords;
            post.Seo.CanonicalUrl = request.CanonicalUrl;
            post.Seo.OgImageUrl = request.OgImageUrl;

            if (!string.IsNullOrEmpty(post.SelectedTemplateId))
            {
                var draftDto = MapToDetailDto(post);
                post.PreRenderedLiquidHtml = await _templateRenderer.RenderAsync(post.SelectedTemplateId, draftDto, ct);
            }
            else
            {
                post.PreRenderedLiquidHtml = null;
            }

            await db.SaveChangesAsync(ct);
            await _cacheStore.EvictByTagAsync("public-content", ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Posts, AppFeatures.Actions.Delete)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var post = await db.Posts.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (post is null)
                return ServiceResult.Fail("Post not found.");

            db.Posts.Remove(post);
            await db.SaveChangesAsync(ct);
            await _cacheStore.EvictByTagAsync("public-content", ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task<bool> SeoUrlExistsAsync(string seoUrl, Guid? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.Posts.AsNoTracking().Where(x => x.SeoUrl == seoUrl);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    private static PostDetailDto MapToDetailDto(Post x)
    {
        var now = DateTime.UtcNow;
        return new PostDetailDto
        {
            Id = x.Id,
            Title = x.Title,
            SeoUrl = x.SeoUrl,
            ShortDescription = x.ShortDescription,
            ContentHtml = x.ContentHtml,
            PreRenderedLiquidHtml = x.PreRenderedLiquidHtml,
            SelectedTemplateId = x.SelectedTemplateId,
            Status = x.Status,
            ValidFrom = x.ValidFrom,
            ValidTo = x.ValidTo,
            IsCurrentlyActive = x.Status == PostStatus.Published
                && (x.ValidFrom == null || x.ValidFrom <= now)
                && (x.ValidTo == null || x.ValidTo >= now),
            Author = x.Author,
            Language = x.Language,
            Seo = new SeoMetadataDto
            {
                MetaTitle = x.Seo.MetaTitle,
                MetaDescription = x.Seo.MetaDescription,
                MetaKeywords = x.Seo.MetaKeywords,
                CanonicalUrl = x.Seo.CanonicalUrl,
                OgImageUrl = x.Seo.OgImageUrl
            },
            Multimedia = x.Multimedia
                .OrderBy(m => m.DisplayOrder)
                .Select(m => new PostMultimediaDto
                {
                    Id = m.Id,
                    PostId = m.PostId,
                    Name = m.Name,
                    Description = m.Description,
                    FileUrl = m.FileUrl,
                    MediaType = m.MediaType,
                    DisplayOrder = m.DisplayOrder,
                    IsPrimary = m.IsPrimary
                })
                .ToList(),
            CreatedAt = x.CreatedAt,
            CreatedBy = x.CreatedBy
        };
    }
}
