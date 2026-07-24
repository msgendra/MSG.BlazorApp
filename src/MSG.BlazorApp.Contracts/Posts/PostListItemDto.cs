using MSG.BlazorApp.Domain.Entities.Posts;

namespace MSG.BlazorApp.Contracts.Posts;

public class PostListItemDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string SeoUrl { get; init; } = string.Empty;
    public string ShortDescription { get; init; } = string.Empty;
    public string? FeaturedImage { get; init; }
    public string Author { get; init; } = string.Empty;
    public string Language { get; init; } = string.Empty;
    public PostStatus Status { get; init; }
    public DateTime? ValidFrom { get; init; }
    public DateTime? ValidTo { get; init; }
    public bool IsCurrentlyActive { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
