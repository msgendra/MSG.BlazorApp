using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Currencies;

namespace MSG.BlazorApp.Application.Interfaces;

public interface ICurrencyService
{
    Task<ServiceResult<PagedResult<CurrencyDto>>> GetPagedAsync(PagedCurrencyRequest request, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<CurrencyDto>>> GetEnabledAsync(CancellationToken ct = default);
    Task<ServiceResult<CurrencyDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<CurrencyDto>> CreateAsync(CreateCurrencyRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateCurrencyRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> IsoExistsAsync(string iso, int? excludeId = null, CancellationToken ct = default);
}
