using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Georeferences;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Common;
using MSG.BlazorApp.Infrastructure.Persistence;

namespace MSG.BlazorApp.Infrastructure.Services;

public class CountryService : ICountryService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<CountryService> _logger;

    public CountryService(
        IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<CountryService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<CountryDto>>> GetPagedAsync(
        PagedCountryRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.Countries.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Name.ToLower().Contains(search)
                    || x.ISO2.ToLower().Contains(search)
                    || x.ISO3.ToLower().Contains(search));
            }

            query = request.SortLabel switch
            {
                "ISO2" => request.SortAscending
                    ? query.OrderBy(x => x.ISO2)
                    : query.OrderByDescending(x => x.ISO2),
                "Name" => request.SortAscending
                    ? query.OrderBy(x => x.Name)
                    : query.OrderByDescending(x => x.Name),
                "CreatedAt" => request.SortAscending
                    ? query.OrderBy(x => x.CreatedAt)
                    : query.OrderByDescending(x => x.CreatedAt),
                _ => query.OrderBy(x => x.ISO2)
            };

            var totalCount = await query.CountAsync(ct);
            var items = await query
                .Skip(request.Page * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToDto(x))
                .ToListAsync(ct);

            return ServiceResult<PagedResult<CountryDto>>.Ok(new PagedResult<CountryDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<CountryDto>>(_logger, ex, nameof(GetPagedAsync)); }
    }

    public async Task<ServiceResult<IReadOnlyList<CountryDto>>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var items = await db.Countries.AsNoTracking()
                .Where(x => x.IsEnabled)
                .OrderBy(x => x.Name)
                .Select(x => MapToDto(x))
                .ToListAsync(ct);

            return ServiceResult<IReadOnlyList<CountryDto>>.Ok(items);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<CountryDto>>(_logger, ex, nameof(GetAllAsync)); }
    }

    public async Task<ServiceResult<CountryDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var country = await db.Countries.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (country is null)
                return ServiceResult<CountryDto>.Fail("Country not found.");

            return ServiceResult<CountryDto>.Ok(MapToDto(country));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<CountryDto>(_logger, ex, nameof(GetByIdAsync)); }
    }

    public async Task<ServiceResult<CountryDto>> CreateAsync(CreateCountryRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Countries, AppFeatures.Actions.Add)))
            return ServiceResult<CountryDto>.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var country = new Country
            {
                Name = request.Name,
                ISO2 = request.ISO2.ToUpperInvariant(),
                ISO3 = request.ISO3.ToUpperInvariant(),
                ISONumeric = request.ISONumeric,
                PhonePrefix = request.PhonePrefix,
                IsEnabled = request.IsEnabled
            };
            db.Countries.Add(country);
            await db.SaveChangesAsync(ct);
            return ServiceResult<CountryDto>.Ok(MapToDto(country));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<CountryDto>(_logger, ex, nameof(CreateAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdateCountryRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Countries, AppFeatures.Actions.Edit)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var country = await db.Countries.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (country is null)
                return ServiceResult.Fail("Country not found.");

            country.Name = request.Name;
            country.ISO2 = request.ISO2.ToUpperInvariant();
            country.ISO3 = request.ISO3.ToUpperInvariant();
            country.ISONumeric = request.ISONumeric;
            country.PhonePrefix = request.PhonePrefix;
            country.IsEnabled = request.IsEnabled;
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Countries, AppFeatures.Actions.Delete)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var hasProvinces = await db.Provinces.AnyAsync(x => x.CountryId == id, ct);
            if (hasProvinces)
                return ServiceResult.Fail("Cannot delete country with active provinces.");

            var country = await db.Countries.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (country is null)
                return ServiceResult.Fail("Country not found.");

            db.Countries.Remove(country);
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task<bool> Iso2ExistsAsync(string iso2, int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var upper = iso2.ToUpperInvariant();
        var query = db.Countries.AsNoTracking()
            .Where(x => x.ISO2 == upper);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    public async Task<bool> Iso3ExistsAsync(string iso3, int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var upper = iso3.ToUpperInvariant();
        var query = db.Countries.AsNoTracking()
            .Where(x => x.ISO3 == upper);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    private static CountryDto MapToDto(Country x) => new()
    {
        Id = x.Id,
        Name = x.Name,
        ISO2 = x.ISO2,
        ISO3 = x.ISO3,
        ISONumeric = x.ISONumeric,
        PhonePrefix = x.PhonePrefix,
        IsEnabled = x.IsEnabled,
        CreatedAt = x.CreatedAt,
        CreatedBy = x.CreatedBy
    };
}
