using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.ItemCategories;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class ItemCategoryService : IItemCategoryService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IWebHostEnvironment _env;
    private readonly ICurrentUserService _currentUser;
    private readonly IOutputCacheStore _cacheStore;
    private readonly ILogger<ItemCategoryService> _logger;

    private const string UploadFolder = "ItemCategories";

    private static readonly HashSet<string> AllowedExtensions =
        [".jpg", ".jpeg", ".png", ".webp", ".gif"];

    public ItemCategoryService(
        IDbContextFactory<AppDbContext> dbFactory,
        IWebHostEnvironment env,
        ICurrentUserService currentUser,
        IOutputCacheStore cacheStore,
        ILogger<ItemCategoryService> logger)
    {
        _dbFactory = dbFactory;
        _env = env;
        _currentUser = currentUser;
        _cacheStore = cacheStore;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<ItemCategoryDto>>> GetPagedAsync(
        PagedItemCategoryRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.ItemCategories.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Name.ToLower().Contains(search));
            }

            query = request.SortLabel switch
            {
                "Name" => request.SortAscending
                    ? query.OrderBy(x => x.Name)
                    : query.OrderByDescending(x => x.Name),
                "CreatedAt" => request.SortAscending
                    ? query.OrderBy(x => x.CreatedAt)
                    : query.OrderByDescending(x => x.CreatedAt),
                _ => query.OrderBy(x => x.Name)
            };

            var totalCount = await query.CountAsync(ct);
            var items = await query
                .Skip(request.Page * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToDto(x))
                .ToListAsync(ct);

            return ServiceResult<PagedResult<ItemCategoryDto>>.Ok(new PagedResult<ItemCategoryDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<ItemCategoryDto>>(_logger, ex, nameof(GetPagedAsync)); }
    }

    public async Task<ServiceResult<ItemCategoryDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var cat = await db.ItemCategories.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (cat is null)
                return ServiceResult<ItemCategoryDto>.Fail("Category not found.");

            return ServiceResult<ItemCategoryDto>.Ok(MapToDto(cat));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<ItemCategoryDto>(_logger, ex, nameof(GetByIdAsync)); }
    }

    public async Task<ServiceResult<ItemCategoryDto>> CreateAsync(CreateItemCategoryRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Add)))
            return ServiceResult<ItemCategoryDto>.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var entity = new ItemCategory
            {
                Name = request.Name,
                Description = request.Description,
                ImageUrl = request.ImageUrl,
                IsActive = request.IsActive
            };
            db.ItemCategories.Add(entity);
            await db.SaveChangesAsync(ct);
            await _cacheStore.EvictByTagAsync("public-content", ct);
            return ServiceResult<ItemCategoryDto>.Ok(MapToDto(entity));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<ItemCategoryDto>(_logger, ex, nameof(CreateAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdateItemCategoryRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Edit)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var cat = await db.ItemCategories.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (cat is null)
                return ServiceResult.Fail("Category not found.");

            cat.Name = request.Name;
            cat.Description = request.Description;
            cat.ImageUrl = request.ImageUrl;
            cat.IsActive = request.IsActive;
            await db.SaveChangesAsync(ct);
            await _cacheStore.EvictByTagAsync("public-content", ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.ItemCategories, AppFeatures.Actions.Delete)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var cat = await db.ItemCategories.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (cat is null)
                return ServiceResult.Fail("Category not found.");

            var hasItems = await db.Items
                .AsNoTracking()
                .AnyAsync(x => x.CategoryId == id, ct);
            if (hasItems)
                return ServiceResult.Fail("Cannot delete a category that has related items.");

            var imageUrl = cat.ImageUrl;
            db.ItemCategories.Remove(cat);
            await db.SaveChangesAsync(ct);

            TryDeleteImageFile(imageUrl);
            await _cacheStore.EvictByTagAsync("public-content", ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task<ServiceResult<IReadOnlyList<ItemCategoryDto>>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var items = await db.ItemCategories.AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => MapToDto(x))
                .ToListAsync(ct);

            return ServiceResult<IReadOnlyList<ItemCategoryDto>>.Ok(items);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<ItemCategoryDto>>(_logger, ex, nameof(GetAllAsync)); }
    }

    public async Task<bool> NameExistsAsync(string name, int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.ItemCategories.AsNoTracking()
            .Where(x => x.Name.ToLower() == name.ToLower());
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    public async Task<ServiceResult<string>> SaveImageAsync(
        Stream imageStream, string fileName, CancellationToken ct = default)
    {
        if (!UploadFileValidator.IsAllowedExtension(fileName, AllowedExtensions))
            return ServiceResult<string>.Fail("Unsupported file type.");

        try
        {
            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", UploadFolder);
            Directory.CreateDirectory(uploadsDir);

            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            if (string.IsNullOrEmpty(ext)) ext = ".jpg";

            var savedFile = $"{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(uploadsDir, savedFile);

            await using var fs = File.Create(fullPath);
            await imageStream.CopyToAsync(fs, ct);

            return ServiceResult<string>.Ok($"/uploads/{UploadFolder}/{savedFile}");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<string>(_logger, ex, nameof(SaveImageAsync)); }
    }

    private void TryDeleteImageFile(string? imageUrl)
    {
        if (string.IsNullOrEmpty(imageUrl)) return;
        var prefix = $"/uploads/{UploadFolder}/";
        if (!imageUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            var fullPath = Path.Combine(_env.WebRootPath, imageUrl.TrimStart('/'));
            if (File.Exists(fullPath)) File.Delete(fullPath);
        }
        catch { /* best-effort cleanup */ }
    }

    private static ItemCategoryDto MapToDto(ItemCategory x) => new()
    {
        Id = x.Id,
        Name = x.Name,
        Description = x.Description,
        ImageUrl = x.ImageUrl,
        IsActive = x.IsActive,
        CreatedAt = x.CreatedAt,
        CreatedBy = x.CreatedBy
    };
}
