using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.LinkedIn;

namespace MSG.BlazorApp.Application.Features.LinkedIn;

public interface ILinkedInPostService
{
    Task<ServiceResult<List<LinkedInPostDto>>> PublishAsync(CreateLinkedInPostRequest request, CancellationToken ct = default);
    Task<ServiceResult<PagedResult<LinkedInPostDto>>> GetPagedAsync(PagedLinkedInPostRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int postId, CancellationToken ct = default);
}
