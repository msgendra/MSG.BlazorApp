using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Application.Features.Posts;

public interface IPostTemplateRenderer
{
    IReadOnlyList<string> GetAvailableTemplateIds();
    Task<string> RenderAsync(string templateId, PostDetailDto post, CancellationToken ct = default);
}
