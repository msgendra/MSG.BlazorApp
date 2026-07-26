using Microsoft.AspNetCore.Components;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Items;

public partial class ItemGalleryCarousel
{
    [Parameter] public IReadOnlyList<string> ImageUrls { get; set; } = [];
    [Parameter] public string AltText { get; set; } = string.Empty;
}
