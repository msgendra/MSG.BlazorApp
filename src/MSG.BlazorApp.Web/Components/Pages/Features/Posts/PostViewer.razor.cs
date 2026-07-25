using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public enum ArticleViewMode { Card, ListItem, Detail }

public partial class PostViewer
{
    [Parameter] public ArticleViewMode Mode { get; set; } = ArticleViewMode.Card;
    [Parameter] public PostListItemDto? ListItem { get; set; }
    [Parameter] public PostDetailDto? Detail { get; set; }
    [Parameter] public bool ShowActiveBadge { get; set; } = true;
}
