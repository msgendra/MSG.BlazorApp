using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Items;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Items;

public partial class PublicItemList
{
    private const int PageSize = 12;

    [Inject] private IItemService ItemService { get; set; } = default!;
    [Inject] private IItemTemplateRenderer TemplateRenderer { get; set; } = default!;

    [SupplyParameterFromQuery(Name = "page")] private string? PageRaw { get; set; }

    private PagedResultView? _result;
    private Dictionary<int, string> _renderedCards = [];

    private bool HasPrevious => _result is not null && _result.Page > 0;
    private bool HasNext => _result is not null && (_result.Page + 1) * _result.PageSize < _result.TotalCount;

    protected override async Task OnInitializedAsync()
    {
        var page = int.TryParse(PageRaw, out var parsedPage) && parsedPage >= 0 ? parsedPage : 0;
        var result = await ItemService.GetPagedAsync(new PagedItemRequest
        {
            Page = page,
            PageSize = PageSize,
            ActiveOnly = true
        });

        var items = result.Success ? result.Data!.Items : [];

        _renderedCards = [];
        foreach (var item in items)
        {
            _renderedCards[item.Id] = await TemplateRenderer.RenderAsync("item-card", item);
        }

        _result = new PagedResultView
        {
            Items = items,
            Page = page,
            PageSize = PageSize,
            TotalCount = result.Success ? result.Data!.TotalCount : 0
        };
    }

    private sealed class PagedResultView
    {
        public IReadOnlyList<ItemDto> Items { get; init; } = [];
        public int Page { get; init; }
        public int PageSize { get; init; }
        public int TotalCount { get; init; }
    }
}
