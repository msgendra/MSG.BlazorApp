using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Georeferences;

namespace MSG.BlazorApp.Application.Interfaces;

public interface ICountryService
{
    Task<ServiceResult<PagedResult<CountryDto>>> GetPagedAsync(PagedCountryRequest request, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<CountryDto>>> GetAllAsync(CancellationToken ct = default);
    Task<ServiceResult<CountryDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<CountryDto>> CreateAsync(CreateCountryRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateCountryRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> Iso2ExistsAsync(string iso2, int? excludeId = null, CancellationToken ct = default);
    Task<bool> Iso3ExistsAsync(string iso3, int? excludeId = null, CancellationToken ct = default);
}
