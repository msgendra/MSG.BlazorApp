using MSG.BlazorApp.Domain.Entities.Posts;

namespace MSG.BlazorApp.Contracts.Posts;

public class PostDetailDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string SeoUrl { get; init; } = string.Empty;
    public string ShortDescription { get; init; } = string.Empty;
    public string ContentHtml { get; init; } = string.Empty;
    public string? PreRenderedLiquidHtml { get; init; }
    public string? SelectedTemplateId { get; init; }
    public PostStatus Status { get; init; }
    public DateTime? ValidFrom { get; init; }
    public DateTime? ValidTo { get; init; }
    public bool IsCurrentlyActive { get; init; }
    public string Author { get; init; } = string.Empty;
    public string Language { get; init; } = string.Empty;
    public SeoMetadataDto Seo { get; init; } = new();
    public IReadOnlyList<PostMultimediaDto> Multimedia { get; init; } = [];
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
