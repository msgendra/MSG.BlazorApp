using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Currencies;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class CurrencyService : ICurrencyService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<CurrencyService> _logger;

    public CurrencyService(
        IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<CurrencyService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<CurrencyDto>>> GetPagedAsync(
        PagedCurrencyRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.Currencies.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Name.ToLower().Contains(search)
                    || x.ISO.ToLower().Contains(search));
            }

            query = request.SortLabel switch
            {
                "ISO" => request.SortAscending
                    ? query.OrderBy(x => x.ISO)
                    : query.OrderByDescending(x => x.ISO),
                "Name" => request.SortAscending
                    ? query.OrderBy(x => x.Name)
                    : query.OrderByDescending(x => x.Name),
                "CreatedAt" => request.SortAscending
                    ? query.OrderBy(x => x.CreatedAt)
                    : query.OrderByDescending(x => x.CreatedAt),
                _ => query.OrderBy(x => x.ISO)
            };

            var totalCount = await query.CountAsync(ct);
            var items = await query
                .Skip(request.Page * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToDto(x))
                .ToListAsync(ct);

            return ServiceResult<PagedResult<CurrencyDto>>.Ok(new PagedResult<CurrencyDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<CurrencyDto>>(_logger, ex, nameof(GetPagedAsync)); }
    }

    public async Task<ServiceResult<IReadOnlyList<CurrencyDto>>> GetEnabledAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var items = await db.Currencies.AsNoTracking()
                .Where(x => x.IsEnabled)
                .OrderBy(x => x.ISO)
                .Select(x => MapToDto(x))
                .ToListAsync(ct);

            return ServiceResult<IReadOnlyList<CurrencyDto>>.Ok(items);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<CurrencyDto>>(_logger, ex, nameof(GetEnabledAsync)); }
    }

    public async Task<ServiceResult<CurrencyDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var currency = await db.Currencies.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (currency is null)
                return ServiceResult<CurrencyDto>.Fail("Currency not found.");

            return ServiceResult<CurrencyDto>.Ok(MapToDto(currency));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<CurrencyDto>(_logger, ex, nameof(GetByIdAsync)); }
    }

    public async Task<ServiceResult<CurrencyDto>> CreateAsync(CreateCurrencyRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Currencies, AppFeatures.Actions.Add)))
            return ServiceResult<CurrencyDto>.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var currency = new Currency
            {
                Name = request.Name,
                ISO = request.ISO.ToUpperInvariant(),
                IsEnabled = request.IsEnabled
            };
            db.Currencies.Add(currency);
            await db.SaveChangesAsync(ct);
            return ServiceResult<CurrencyDto>.Ok(MapToDto(currency));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<CurrencyDto>(_logger, ex, nameof(CreateAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdateCurrencyRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Currencies, AppFeatures.Actions.Edit)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var currency = await db.Currencies.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (currency is null)
                return ServiceResult.Fail("Currency not found.");

            currency.Name = request.Name;
            currency.ISO = request.ISO.ToUpperInvariant();
            currency.IsEnabled = request.IsEnabled;
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Currencies, AppFeatures.Actions.Delete)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var hasItems = await db.Items.AnyAsync(x => x.CurrencyId == id, ct);
            if (hasItems)
                return ServiceResult.Fail("Cannot delete currency with active items.");

            var currency = await db.Currencies.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (currency is null)
                return ServiceResult.Fail("Currency not found.");

            db.Currencies.Remove(currency);
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task<bool> IsoExistsAsync(string iso, int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var upper = iso.ToUpperInvariant();
        var query = db.Currencies.AsNoTracking()
            .Where(x => x.ISO == upper);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    private static CurrencyDto MapToDto(Currency x) => new()
    {
        Id = x.Id,
        Name = x.Name,
        ISO = x.ISO,
        IsEnabled = x.IsEnabled,
        CreatedAt = x.CreatedAt,
        CreatedBy = x.CreatedBy
    };
}
