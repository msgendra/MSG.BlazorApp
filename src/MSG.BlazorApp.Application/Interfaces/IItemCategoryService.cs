using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.ItemCategories;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IItemCategoryService
{
    Task<ServiceResult<PagedResult<ItemCategoryDto>>> GetPagedAsync(PagedItemCategoryRequest request, CancellationToken ct = default);
    Task<ServiceResult<ItemCategoryDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<ItemCategoryDto>> CreateAsync(CreateItemCategoryRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateItemCategoryRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<string>> SaveImageAsync(Stream imageStream, string fileName, CancellationToken ct = default);
    Task<bool> NameExistsAsync(string name, int? excludeId = null, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<ItemCategoryDto>>> GetAllAsync(CancellationToken ct = default);
}
