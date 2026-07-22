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

public class CityService : ICityService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<CityService> _logger;

    public CityService(IDbContextFactory<AppDbContext> dbFactory, ICurrentUserService currentUser, ILogger<CityService> logger)
    {
        _dbFactory = dbFactory;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<CityDto>>> GetPagedAsync(
        PagedCityRequest request, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            IQueryable<City> query = db.Cities.AsNoTracking()
                .Include(c => c.Province)
                .ThenInclude(p => p.Country);

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(x => x.Name.ToLower().Contains(search)
                    || x.Province.Name.ToLower().Contains(search)
                    || x.Province.Country.Name.ToLower().Contains(search));
            }

            if (request.ProvinceId.HasValue)
                query = query.Where(x => x.ProvinceId == request.ProvinceId.Value);

            if (request.CountryId.HasValue)
                query = query.Where(x => x.Province.CountryId == request.CountryId.Value);

            query = request.SortLabel switch
            {
                "Name" => request.SortAscending
                    ? query.OrderBy(x => x.Name)
                    : query.OrderByDescending(x => x.Name),
                "ProvinceName" => request.SortAscending
                    ? query.OrderBy(x => x.Province.Name)
                    : query.OrderByDescending(x => x.Province.Name),
                "CountryName" => request.SortAscending
                    ? query.OrderBy(x => x.Province.Country.Name)
                    : query.OrderByDescending(x => x.Province.Country.Name),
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

            return ServiceResult<PagedResult<CityDto>>.Ok(new PagedResult<CityDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<PagedResult<CityDto>>(_logger, ex, nameof(GetPagedAsync)); }
    }

    public async Task<ServiceResult<CityDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var city = await db.Cities.AsNoTracking()
                .Include(c => c.Province)
                .ThenInclude(p => p.Country)
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (city is null)
                return ServiceResult<CityDto>.Fail("City not found.");

            return ServiceResult<CityDto>.Ok(MapToDto(city));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<CityDto>(_logger, ex, nameof(GetByIdAsync)); }
    }

    public async Task<ServiceResult<CityDto>> CreateAsync(CreateCityRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Cities, AppFeatures.Actions.Add)))
            return ServiceResult<CityDto>.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var province = await db.Provinces.Include(p => p.Country).FirstOrDefaultAsync(p => p.Id == request.ProvinceId, ct);
            if (province is null)
                return ServiceResult<CityDto>.Fail("Province not found.");

            var city = new City
            {
                Name = request.Name,
                ProvinceId = request.ProvinceId,
                Latitude = request.Latitude,
                Longitude = request.Longitude,
                PostalCodePattern = request.PostalCodePattern
            };
            db.Cities.Add(city);
            await db.SaveChangesAsync(ct);

            city.Province = province;
            return ServiceResult<CityDto>.Ok(MapToDto(city));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail<CityDto>(_logger, ex, nameof(CreateAsync)); }
    }

    public async Task<ServiceResult> UpdateAsync(UpdateCityRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Cities, AppFeatures.Actions.Edit)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var city = await db.Cities.FirstOrDefaultAsync(x => x.Id == request.Id, ct);
            if (city is null)
                return ServiceResult.Fail("City not found.");

            var provinceExists = await db.Provinces.AnyAsync(p => p.Id == request.ProvinceId, ct);
            if (!provinceExists)
                return ServiceResult.Fail("Province not found.");

            city.Name = request.Name;
            city.ProvinceId = request.ProvinceId;
            city.Latitude = request.Latitude;
            city.Longitude = request.Longitude;
            city.PostalCodePattern = request.PostalCodePattern;
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(UpdateAsync)); }
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(AppFeatures.Permission(AppFeatures.Cities, AppFeatures.Actions.Delete)))
            return ServiceResult.Fail("Access denied.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var city = await db.Cities.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (city is null)
                return ServiceResult.Fail("City not found.");

            db.Cities.Remove(city);
            await db.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return ServiceExecution.LogAndFail(_logger, ex, nameof(DeleteAsync)); }
    }

    public async Task<bool> NameExistsAsync(string name, int provinceId, int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.Cities.AsNoTracking()
            .Where(x => x.Name == name && x.ProvinceId == provinceId);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }

    private static CityDto MapToDto(City x) => new()
    {
        Id = x.Id,
        Name = x.Name,
        ProvinceId = x.ProvinceId,
        ProvinceName = x.Province.Name,
        CountryId = x.Province.CountryId,
        CountryName = x.Province.Country.Name,
        Latitude = x.Latitude,
        Longitude = x.Longitude,
        PostalCodePattern = x.PostalCodePattern,
        CreatedAt = x.CreatedAt,
        CreatedBy = x.CreatedBy
    };
}
