using MSG.BlazorApp.Domain.Common;
using MSG.BlazorApp.Domain.Enums;
using MSG.BlazorApp.Domain.ValueObjects;

namespace MSG.BlazorApp.Domain.Entities;

public class Post : SoftDeletableEntity
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SeoUrl { get; set; } = string.Empty;
    public string ShortDescription { get; set; } = string.Empty;
    public string ContentHtml { get; set; } = string.Empty;

    public PostStatus Status { get; set; } = PostStatus.Draft;
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }

    public string Author { get; set; } = string.Empty;
    public string Language { get; set; } = "es";

    public SeoMetadata Seo { get; set; } = new();
    public string? SelectedTemplateId { get; set; }
    public string? PreRenderedLiquidHtml { get; set; }

    public ICollection<PostMultimedia> Multimedia { get; set; } = [];
}
