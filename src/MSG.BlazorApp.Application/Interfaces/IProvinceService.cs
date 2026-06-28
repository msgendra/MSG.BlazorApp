using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Georeferences;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IProvinceService
{
    Task<ServiceResult<PagedResult<ProvinceDto>>> GetPagedAsync(PagedProvinceRequest request, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<ProvinceDto>>> GetAllAsync(int? countryId = null, CancellationToken ct = default);
    Task<ServiceResult<ProvinceDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<ProvinceDto>> CreateAsync(CreateProvinceRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateProvinceRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> NameExistsAsync(string name, int countryId, int? excludeId = null, CancellationToken ct = default);
}
