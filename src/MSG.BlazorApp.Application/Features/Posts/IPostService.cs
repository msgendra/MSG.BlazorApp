using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Application.Features.Posts;

public interface IPostService
{
    Task<ServiceResult<PagedResult<PostListItemDto>>> GetPagedAsync(PagedPostRequest request, CancellationToken ct = default);
    Task<ServiceResult<PostDetailDto>> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<ServiceResult<PostDetailDto>> GetBySeoUrlAsync(string seoUrl, CancellationToken ct = default);
    Task<ServiceResult<PostDetailDto>> CreateAsync(CreatePostRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdatePostRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<bool> SeoUrlExistsAsync(string seoUrl, Guid? excludeId = null, CancellationToken ct = default);
}
