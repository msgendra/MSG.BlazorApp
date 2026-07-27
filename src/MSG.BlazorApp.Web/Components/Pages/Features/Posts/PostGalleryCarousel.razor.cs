using Microsoft.AspNetCore.Components;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public partial class PostGalleryCarousel
{
    [Parameter] public IReadOnlyList<string> ImageUrls { get; set; } = [];
    [Parameter] public string AltText { get; set; } = string.Empty;
}
