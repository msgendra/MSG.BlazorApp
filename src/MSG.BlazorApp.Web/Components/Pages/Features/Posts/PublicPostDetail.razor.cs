using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Web.Components.Pages.Features.Posts;

public partial class PublicPostDetail
{
    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;

    [CascadingParameter] private HttpContext? HttpCtx { get; set; }

    [Parameter] public string SeoUrl { get; set; } = string.Empty;

    private PostDetailDto? _post;
    private bool _notFound;

    protected override async Task OnInitializedAsync()
    {
        var postService = ServiceProvider.GetService<IPostService>();
        if (postService is null)
        {
            SetNotFound();
            return;
        }

        var result = await postService.GetBySeoUrlAsync(SeoUrl);
        if (!result.Success || result.Data is null || !result.Data.IsCurrentlyActive)
        {
            SetNotFound();
            return;
        }

        _post = result.Data;
    }

    private void SetNotFound()
    {
        _notFound = true;
        if (HttpCtx is not null) HttpCtx.Response.StatusCode = StatusCodes.Status404NotFound;
    }
}
