using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public partial class PublicPostList
{
    private const int PageSize = 10;

    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;

    [CascadingParameter] private HttpContext? HttpCtx { get; set; }

    [SupplyParameterFromQuery(Name = "page")] private string? PageRaw { get; set; }

    private PagedResultView? _result;
    private bool _featureDisabled;

    private bool HasPrevious => _result is not null && _result.Page > 0;
    private bool HasNext => _result is not null && (_result.Page + 1) * _result.PageSize < _result.TotalCount;

    protected override async Task OnInitializedAsync()
    {
        var postService = ServiceProvider.GetService<IPostService>();
        if (postService is null)
        {
            _featureDisabled = true;
            if (HttpCtx is not null) HttpCtx.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var page = int.TryParse(PageRaw, out var parsedPage) && parsedPage >= 0 ? parsedPage : 0;
        var result = await postService.GetPagedAsync(new PagedPostRequest
        {
            Page = page,
            PageSize = PageSize,
            ActiveOnly = true
        });

        _result = new PagedResultView
        {
            Items = result.Success ? result.Data!.Items : [],
            Page = page,
            PageSize = PageSize,
            TotalCount = result.Success ? result.Data!.TotalCount : 0
        };
    }

    private sealed class PagedResultView
    {
        public IReadOnlyList<PostListItemDto> Items { get; init; } = [];
        public int Page { get; init; }
        public int PageSize { get; init; }
        public int TotalCount { get; init; }
    }
}
