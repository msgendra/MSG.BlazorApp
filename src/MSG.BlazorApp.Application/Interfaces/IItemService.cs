using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Items;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IItemService
{
    Task<ServiceResult<PagedResult<ItemDto>>> GetPagedAsync(PagedItemRequest request, CancellationToken ct = default);
    Task<ServiceResult<ItemDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<ItemDto>> CreateAsync(CreateItemRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateItemRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> NameExistsAsync(string name, int? excludeId = null, CancellationToken ct = default);
}
