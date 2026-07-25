using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Api.Controllers.Features.Posts;

[ApiController]
[Route("api/posts")]
public class PostsController : ControllerBase
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;

    public PostsController(IServiceProvider serviceProvider, IConfiguration configuration)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
    }

    private bool FeatureDisabled => !_configuration.GetValue<bool>("Features:PostsEnabled");

    /// <summary>
    /// Resolves <see cref="IPostService"/> lazily so a flag-disabled (or otherwise
    /// unregistered) feature degrades to a clean 404 instead of a DI-activation 500 —
    /// mirroring the pattern used by PostList.razor.cs / PostEditor.razor.cs.
    /// </summary>
    private IPostService? ResolvePostService() =>
        FeatureDisabled ? null : _serviceProvider.GetService<IPostService>();

    [HttpGet]
    [Authorize(Policy = "Permission:Posts.View")]
    public async Task<IActionResult> GetPaged([FromQuery] PagedPostRequest request, CancellationToken ct)
    {
        var postService = ResolvePostService();
        if (postService is null) return NotFound();

        var result = await postService.GetPagedAsync(request, ct);
        return result.Success ? Ok(result.Data) : BadRequest(new { message = result.Message });
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = "Permission:Posts.View")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var postService = ResolvePostService();
        if (postService is null) return NotFound();

        var result = await postService.GetByIdAsync(id, ct);
        return result.Success ? Ok(result.Data) : NotFound(new { message = result.Message });
    }

    [HttpGet("by-slug/{seoUrl}")]
    [Authorize(Policy = "Permission:Posts.View")]
    public async Task<IActionResult> GetBySeoUrl(string seoUrl, CancellationToken ct)
    {
        var postService = ResolvePostService();
        if (postService is null) return NotFound();

        var result = await postService.GetBySeoUrlAsync(seoUrl, ct);
        return result.Success ? Ok(result.Data) : NotFound(new { message = result.Message });
    }

    [HttpPost]
    [Authorize(Policy = "Permission:Posts.Add")]
    public async Task<IActionResult> Create([FromBody] CreatePostRequest request, CancellationToken ct)
    {
        var postService = ResolvePostService();
        if (postService is null) return NotFound();

        var result = await postService.CreateAsync(request, ct);
        if (!result.Success || result.Data is null)
            return MapFailure(result.Message);

        return CreatedAtAction(nameof(GetById), new { id = result.Data.Id }, result.Data);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "Permission:Posts.Edit")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePostRequest request, CancellationToken ct)
    {
        var postService = ResolvePostService();
        if (postService is null) return NotFound();

        if (id != request.Id)
            return BadRequest(new { message = "Route id and request Id must match." });

        var result = await postService.UpdateAsync(request, ct);
        return result.Success ? NoContent() : MapFailure(result.Message);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "Permission:Posts.Delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var postService = ResolvePostService();
        if (postService is null) return NotFound();

        var result = await postService.DeleteAsync(id, ct);
        return result.Success ? NoContent() : MapFailure(result.Message);
    }

    private IActionResult MapFailure(string? message) => message switch
    {
        "Access denied." => Forbid(),
        "Post not found." => NotFound(new { message }),
        _ => BadRequest(new { message })
    };
}
