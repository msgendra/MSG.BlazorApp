using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Items;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ItemService : IItemService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly IOutputCacheStore _cacheStore;
    private readonly ILogger<ItemService> _logger;

    public ItemService(
        IDbContextFactory<AppDbContext> dbFactory,
        ICurrentUserService currentUser,
        IOutputCacheStore cacheStore,
        ILogger<ItemService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _cacheStore = cacheStore;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<ItemDto>>> GetPagedAsync(
        PagedItemRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.Items.AsNoTracking()
                .Include(x => x.Currency)
                .Include(x => x.Category)
                .Include(x => x.Multimedia)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Name.ToLower().Contains(search));
            }

            if (request.ActiveOnly)
            {
                query = query.Where(x => x.IsActive && x.Category.IsActive);
            }

            if (request.CategoryId.HasValue)
            {
                query = query.Where(x => x.CategoryId == request.CategoryId.Value);
            }

            query = request.SortLabel switch
            {
                "Name" => request.SortAscending
                    ? query.OrderBy(x => x.Name)
                    : query.OrderByDescending(x => x.Name),
                "CategoryName" => request.SortAscending
                    ? query.OrderBy(x => x.Category.Name)
                    : query.OrderByDescending(x => x.Category.Name),
                "Price" => request.SortAscending
                    ? query.OrderBy(x => x.Price)
                    : query.OrderByDescending(x => x.Price),
                "CreatedAt" => request.SortAscending
                    ? query.OrderBy(x => x.CreatedAt)
                    : query.OrderByDescending(x => x.CreatedAt),
                _ => query.OrderBy(x => x.Name)
            };

            var totalCount = await query.CountAsync(ct);
            var items = await query
                .Skip(request.Page * request.PageSize)
                .Take(request.PageSize)
                .Select(x => new ItemDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    Description = x.Description,
                    CurrencyId = x.CurrencyId,
                    CurrencyISO = x.Currency.ISO,
                    Price = x.Price,
                    CategoryId = x.CategoryId,
                    CategoryName = x.Category.Name,
                    IsActive = x.IsActive,
                    IsCurrentlyActive = x.IsActive && x.Category.IsActive,
                    CoverImageUrl = x.Multimedia
                        .OrderByDescending(m => m.IsPrimary)
                        .ThenBy(m => m.DisplayOrder)
                        .Select(m => (string?)m.FileUrl)
                        .FirstOrDefault(),
                    Multimedia = x.Multimedia.Select(m => new ItemMultimediaDto
                    {
                        Id = m.Id,
                        FileUrl = m.FileUrl,
                        IsPrimary = m.IsPrimary,
                        DisplayOrder = m.DisplayOrder
                    }).ToList(),
                    CreatedAt = x.CreatedAt,
                    CreatedBy = x.CreatedBy
                })
                .ToListAsync(ct);

            return ServiceResult<PagedResult<ItemDto>>.Ok(new PagedResult<ItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<ItemDto>>(_logger, ex, nameof(GetPagedAsync)); }
    }

    public async Task<ServiceResult<ItemDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var item = await db.Items.AsNoTracking()
                .Include(x => x.Currency)
                .Include(x => x.Category)
                .Include(x => x.Multimedia.OrderBy(m => m.DisplayOrder))
                .FirstOrDefaultAsync(x => x.Id == id, ct);

            if (item is null)
                return ServiceResult<ItemDto>.Fail("Item not found.");

            return ServiceResult<ItemDto>.Ok(MapToDto(item));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<ItemDto>(_logger, ex, nameof(GetByIdAsync)); }
    }

    public async Task<ServiceResult<ItemDto>> CreateAsync(CreateItemRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Items, AppFeatures.Actions.Add)))
            return ServiceResult<ItemDto>.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var item = new Item
            {
                Name = request.Name,
                Description = request.Description,
                CurrencyId = request.CurrencyId,
                Price = request.Price,
                CategoryId = request.CategoryId,
                IsActive = request.IsActive
            };
            db.Items.Add(item);
            await db.SaveChangesAsync(ct);

            var created = await db.Items.AsNoTracking()
                .Include(x => x.Currency)
                .Include(x => x.Category)
                .Include(x => x.Multimedia)
                .FirstAsync(x => x.Id == item.Id, ct);

            await _cacheStore.EvictByTagAsync("public-content", ct);
            return ServiceResult<ItemDto>.Ok(MapToDto(created));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<ItemDto>(_logger, ex, nameof(CreateAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdateItemRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Items, AppFeatures.Actions.Edit)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var item = await db.Items.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (item is null)
                return ServiceResult.Fail("Item not found.");

            item.Name = request.Name;
            item.Description = request.Description;
            item.CurrencyId = request.CurrencyId;
            item.Price = request.Price;
            item.CategoryId = request.CategoryId;
            item.IsActive = request.IsActive;
            await db.SaveChangesAsync(ct);
            await _cacheStore.EvictByTagAsync("public-content", ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Items, AppFeatures.Actions.Delete)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var item = await db.Items.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (item is null)
                return ServiceResult.Fail("Item not found.");

            db.Items.Remove(item);
            await db.SaveChangesAsync(ct);
            await _cacheStore.EvictByTagAsync("public-content", ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task EvictPublicCacheAsync(CancellationToken ct = default)
    {
        // No permission check: this only clears a cache tag, which is safe for anyone to do --
        // worst case it re-evicts an already-evicted tag and costs a few cache misses.
        await _cacheStore.EvictByTagAsync("public-content", ct);
    }

    public async Task<bool> NameExistsAsync(string name, int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.Items.AsNoTracking()
            .Where(x => x.Name.ToLower() == name.ToLower());
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    private static ItemDto MapToDto(Item x) => new()
    {
        Id = x.Id,
        Name = x.Name,
        Description = x.Description,
        CurrencyId = x.CurrencyId,
        CurrencyISO = x.Currency?.ISO ?? string.Empty,
        Price = x.Price,
        CategoryId = x.CategoryId,
        CategoryName = x.Category?.Name ?? string.Empty,
        IsActive = x.IsActive,
        IsCurrentlyActive = x.IsActive && (x.Category?.IsActive ?? false),
        CoverImageUrl = x.Multimedia
            .OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.DisplayOrder)
            .Select(m => (string?)m.FileUrl)
            .FirstOrDefault(),
        Multimedia = x.Multimedia
            .OrderBy(m => m.DisplayOrder)
            .Select(m => new ItemMultimediaDto
            {
                Id = m.Id,
                ItemId = m.ItemId,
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
