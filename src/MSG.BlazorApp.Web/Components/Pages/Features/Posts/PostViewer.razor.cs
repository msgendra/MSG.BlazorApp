using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public enum ArticleViewMode { Card, ListItem, Detail }

public partial class PostViewer
{
    [Parameter] public ArticleViewMode Mode { get; set; } = ArticleViewMode.Card;
    [Parameter] public PostListItemDto? ListItem { get; set; }
    [Parameter] public PostDetailDto? Detail { get; set; }
    [Parameter] public bool ShowActiveBadge { get; set; } = true;

    private const string GalleryTemplateId = "post-with-gallery";

    private bool ShowGalleryCarousel =>
        string.Equals(Detail?.SelectedTemplateId, GalleryTemplateId, StringComparison.OrdinalIgnoreCase)
        && GalleryImageUrls.Count > 0;

    private IReadOnlyList<string> GalleryImageUrls =>
        Detail?.Multimedia
            .Where(m => m.MediaType == MediaType.Image)
            .OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.DisplayOrder)
            .Select(m => m.FileUrl)
            .ToList()
        ?? [];
}
