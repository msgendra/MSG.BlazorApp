using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public partial class SeoHead
{
    [Parameter, EditorRequired] public SeoMetadataDto Seo { get; set; } = default!;
    [Parameter, EditorRequired] public string Title { get; set; } = string.Empty;
}
