using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Items;

namespace MSG.BlazorApp.Application.Interfaces;

public interface IItemMultimediaService
{
    Task<ServiceResult<string>> SaveFileAsync(Stream stream, string fileName, CancellationToken ct = default);
    Task<ServiceResult<ItemMultimediaDto>> AddAsync(AddItemMultimediaRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdateItemMultimediaRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<ServiceResult> ReorderAsync(int itemId, IEnumerable<(int id, int displayOrder)> order, CancellationToken ct = default);
    Task<ServiceResult> SetPrimaryAsync(int multimediaId, int itemId, CancellationToken ct = default);
}
