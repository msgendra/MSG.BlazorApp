using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Languages;

namespace MSG.BlazorApp.Application.Interfaces;

public interface ILanguageService
{
    Task<ServiceResult<PagedResult<LanguageDto>>> GetPagedAsync(PagedLanguageRequest request, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<LanguageDto>>> GetEnabledAsync(CancellationToken ct = default);
    Task<ServiceResult<LanguageDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<LanguageDto>> CreateAsync(CreateLanguageRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateLanguageRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> NameExistsAsync(string name, int? excludeId = null, CancellationToken ct = default);
    Task<bool> CodeExistsAsync(string code, int? excludeId = null, CancellationToken ct = default);
}
