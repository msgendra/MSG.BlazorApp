using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Items;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Items;

public partial class PublicItemDetail
{
    [Inject] private IItemService ItemService { get; set; } = default!;
    [Inject] private IItemTemplateRenderer TemplateRenderer { get; set; } = default!;

    [CascadingParameter] private HttpContext? HttpCtx { get; set; }

    [Parameter] public int Id { get; set; }

    private ItemDto? _item;
    private string? _renderedDetail;
    private bool _notFound;

    protected override async Task OnInitializedAsync()
    {
        var result = await ItemService.GetByIdAsync(Id);
        if (!result.Success || result.Data is null || !result.Data.IsCurrentlyActive)
        {
            _notFound = true;
            if (HttpCtx is not null) HttpCtx.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        _item = result.Data;
        _renderedDetail = await TemplateRenderer.RenderAsync("item-detail", _item);
    }

    private IReadOnlyList<string> GalleryImageUrls =>
        _item?.Multimedia
            .Where(m => m.MediaType == MSG.BlazorApp.Domain.Enums.MediaType.Image)
            .OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.DisplayOrder)
            .Select(m => m.FileUrl)
            .ToList()
        ?? [];
}
