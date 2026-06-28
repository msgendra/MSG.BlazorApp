using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Georeferences;

namespace MSG.BlazorApp.Application.Interfaces;

public interface ICityService
{
    Task<ServiceResult<PagedResult<CityDto>>> GetPagedAsync(PagedCityRequest request, CancellationToken ct = default);
    Task<ServiceResult<CityDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<CityDto>> CreateAsync(CreateCityRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateCityRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> NameExistsAsync(string name, int provinceId, int? excludeId = null, CancellationToken ct = default);
}
