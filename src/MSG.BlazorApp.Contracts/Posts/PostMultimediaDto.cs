using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Contracts.Posts;

public class PostMultimediaDto : IMultimediaItem
{
    public int Id { get; init; }
    public Guid PostId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string FileUrl { get; init; } = string.Empty;
    public MediaType MediaType { get; init; }
    public int DisplayOrder { get; init; }
    public bool IsPrimary { get; init; }
}
