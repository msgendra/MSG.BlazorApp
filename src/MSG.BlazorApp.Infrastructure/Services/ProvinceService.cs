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

public class ProvinceService : IProvinceService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<ProvinceService> _logger;

    public ProvinceService(IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<ProvinceService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<ProvinceDto>>> GetPagedAsync(
        PagedProvinceRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            IQueryable<Province> query = db.Provinces.AsNoTracking().Include(p => p.Country);

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Name.ToLower().Contains(search)
                    || x.Country.Name.ToLower().Contains(search));
            }

            if (request.CountryId.HasValue)
                query = query.Where(x => x.CountryId == request.CountryId.Value);

            query = request.SortLabel switch
            {
                "Name" => request.SortAscending
                    ? query.OrderBy(x => x.Name)
                    : query.OrderByDescending(x => x.Name),
                "CountryName" => request.SortAscending
                    ? query.OrderBy(x => x.Country.Name)
                    : query.OrderByDescending(x => x.Country.Name),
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

            return ServiceResult<PagedResult<ProvinceDto>>.Ok(new PagedResult<ProvinceDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<ProvinceDto>>(_logger, ex, nameof(GetPagedAsync)); }
    }

    public async Task<ServiceResult<IReadOnlyList<ProvinceDto>>> GetAllAsync(int? countryId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var query = db.Provinces.AsNoTracking().Include(p => p.Country).AsQueryable();

            if (countryId.HasValue)
                query = query.Where(x => x.CountryId == countryId.Value);

            var items = await query
                .OrderBy(x => x.Name)
                .Select(x => MapToDto(x))
                .ToListAsync(ct);

            return ServiceResult<IReadOnlyList<ProvinceDto>>.Ok(items);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<IReadOnlyList<ProvinceDto>>(_logger, ex, nameof(GetAllAsync)); }
    }

    public async Task<ServiceResult<ProvinceDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var province = await db.Provinces.AsNoTracking()
                .Include(p => p.Country)
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (province is null)
                return ServiceResult<ProvinceDto>.Fail("Province not found.");

            return ServiceResult<ProvinceDto>.Ok(MapToDto(province));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<ProvinceDto>(_logger, ex, nameof(GetByIdAsync)); }
    }

    public async Task<ServiceResult<ProvinceDto>> CreateAsync(CreateProvinceRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Provinces, AppFeatures.Actions.Add)))
            return ServiceResult<ProvinceDto>.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var countryExists = await db.Countries.AnyAsync(c => c.Id == request.CountryId, ct);
            if (!countryExists)
                return ServiceResult<ProvinceDto>.Fail("Country not found.");

            var province = new Province
            {
                Name = request.Name,
                CountryId = request.CountryId
            };
            db.Provinces.Add(province);
            await db.SaveChangesAsync(ct);

            await db.Entry(province).Reference(p => p.Country).LoadAsync(ct);
            return ServiceResult<ProvinceDto>.Ok(MapToDto(province));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<ProvinceDto>(_logger, ex, nameof(CreateAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdateProvinceRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Provinces, AppFeatures.Actions.Edit)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var province = await db.Provinces.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (province is null)
                return ServiceResult.Fail("Province not found.");

            var countryExists = await db.Countries.AnyAsync(c => c.Id == request.CountryId, ct);
            if (!countryExists)
                return ServiceResult.Fail("Country not found.");

            province.Name = request.Name;
            province.CountryId = request.CountryId;
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Provinces, AppFeatures.Actions.Delete)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var hasCities = await db.Cities.AnyAsync(x => x.ProvinceId == id, ct);
            if (hasCities)
                return ServiceResult.Fail("Cannot delete province with active cities.");

            var province = await db.Provinces.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (province is null)
                return ServiceResult.Fail("Province not found.");

            db.Provinces.Remove(province);
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task<bool> NameExistsAsync(string name, int countryId, int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.Provinces.AsNoTracking()
            .Where(x => x.Name == name && x.CountryId == countryId);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    private static ProvinceDto MapToDto(Province x) => new()
    {
        Id = x.Id,
        Name = x.Name,
        CountryId = x.CountryId,
        CountryName = x.Country.Name,
        CreatedAt = x.CreatedAt,
        CreatedBy = x.CreatedBy
    };
}
