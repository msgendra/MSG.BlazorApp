using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Languages;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class LanguageService : ILanguageService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<LanguageService> _logger;

    public LanguageService(
        IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<LanguageService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<LanguageDto>>> GetPagedAsync(
        PagedLanguageRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.Languages.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Name.ToLower().Contains(search)
                    || x.Code.ToLower().Contains(search));
            }

            query = request.SortLabel switch
            {
                "Code" => request.SortAscending
                    ? query.OrderBy(x => x.Code)
                    : query.OrderByDescending(x => x.Code),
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

            return ServiceResult<PagedResult<LanguageDto>>.Ok(new PagedResult<LanguageDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<LanguageDto>>(_logger, ex, nameof(GetPagedAsync)); }
    }

    public async Task<ServiceResult<IReadOnlyList<LanguageDto>>> GetEnabledAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var items = await db.Languages.AsNoTracking()
                .Where(x => x.IsEnabled)
                .OrderBy(x => x.Name)
                .Select(x => MapToDto(x))
                .ToListAsync(ct);

            return ServiceResult<IReadOnlyList<LanguageDto>>.Ok(items);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<LanguageDto>>(_logger, ex, nameof(GetEnabledAsync)); }
    }

    public async Task<ServiceResult<LanguageDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var language = await db.Languages.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (language is null)
                return ServiceResult<LanguageDto>.Fail("Language not found.");

            return ServiceResult<LanguageDto>.Ok(MapToDto(language));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<LanguageDto>(_logger, ex, nameof(GetByIdAsync)); }
    }

    public async Task<ServiceResult<LanguageDto>> CreateAsync(CreateLanguageRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Languages, AppFeatures.Actions.Add)))
            return ServiceResult<LanguageDto>.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var language = new Language
            {
                Name = request.Name.Trim(),
                Code = request.Code.Trim().ToLowerInvariant(),
                IsEnabled = request.IsEnabled
            };
            db.Languages.Add(language);
            await db.SaveChangesAsync(ct);
            return ServiceResult<LanguageDto>.Ok(MapToDto(language));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<LanguageDto>(_logger, ex, nameof(CreateAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdateLanguageRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Languages, AppFeatures.Actions.Edit)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var language = await db.Languages.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (language is null)
                return ServiceResult.Fail("Language not found.");

            language.Name = request.Name.Trim();
            language.Code = request.Code.Trim().ToLowerInvariant();
            language.IsEnabled = request.IsEnabled;
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Languages, AppFeatures.Actions.Delete)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var language = await db.Languages.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (language is null)
                return ServiceResult.Fail("Language not found.");

            db.Languages.Remove(language);
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task<bool> NameExistsAsync(string name, int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var normalized = name.Trim().ToLower();
        var query = db.Languages.AsNoTracking()
            .Where(x => x.Name.ToLower() == normalized);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    public async Task<bool> CodeExistsAsync(string code, int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var normalized = code.Trim().ToLower();
        var query = db.Languages.AsNoTracking()
            .Where(x => x.Code.ToLower() == normalized);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    private static LanguageDto MapToDto(Language x) => new()
    {
        Id = x.Id,
        Name = x.Name,
        Code = x.Code,
        IsEnabled = x.IsEnabled,
        CreatedAt = x.CreatedAt,
        CreatedBy = x.CreatedBy
    };
}
