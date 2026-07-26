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

    /// <summary>
    /// Evicts the shared public-content output cache tag. Needed when a caller mutates
    /// item-related data through another service (e.g. attaching multimedia to a newly created
    /// item) and must re-evict so the cache reflects the final, complete state.
    /// </summary>
    Task EvictPublicCacheAsync(CancellationToken ct = default);
}
