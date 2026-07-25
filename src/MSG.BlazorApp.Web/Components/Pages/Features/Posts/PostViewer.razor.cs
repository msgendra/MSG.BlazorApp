using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Contracts.Posts;
using MSG.BlazorApp.Domain.Enums;
using MudBlazor;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public enum ArticleViewMode { Card, ListItem, Detail }

public partial class PostViewer
{
    [Parameter] public ArticleViewMode Mode { get; set; } = ArticleViewMode.Card;
    [Parameter] public PostListItemDto? ListItem { get; set; }
    [Parameter] public PostDetailDto? Detail { get; set; }

    private static string MediaIcon(MediaType type) => type switch
    {
        MediaType.Video => Icons.Material.Filled.VideoFile,
        MediaType.Audio => Icons.Material.Filled.AudioFile,
        _ => Icons.Material.Filled.Image
    };
}
