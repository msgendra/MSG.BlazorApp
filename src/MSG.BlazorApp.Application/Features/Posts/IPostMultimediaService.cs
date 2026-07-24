using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Application.Features.Posts;

public interface IPostMultimediaService
{
    Task<ServiceResult<string>> SaveFileAsync(Stream stream, string fileName, CancellationToken ct = default);
    Task<ServiceResult<PostMultimediaDto>> AddAsync(AddPostMultimediaRequest request, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(UpdatePostMultimediaRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<ServiceResult> SetPrimaryAsync(int multimediaId, Guid postId, CancellationToken ct = default);
}
