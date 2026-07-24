using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Posts;

namespace MSG.BlazorApp.Api.Controllers.Features.Posts;

[ApiController]
[Route("api/posts")]
public class PostsController : ControllerBase
{
    private readonly IPostService _postService;
    private readonly IConfiguration _configuration;

    public PostsController(IPostService postService, IConfiguration configuration)
    {
        _postService = postService;
        _configuration = configuration;
    }

    private bool FeatureDisabled => !_configuration.GetValue<bool>("Features:PostsEnabled");

    [HttpGet]
    [Authorize(Policy = "Permission:Posts.View")]
    public async Task<IActionResult> GetPaged([FromQuery] PagedPostRequest request, CancellationToken ct)
    {
        if (FeatureDisabled) return NotFound();

        var result = await _postService.GetPagedAsync(request, ct);
        return result.Success ? Ok(result.Data) : BadRequest(new { message = result.Message });
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = "Permission:Posts.View")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        if (FeatureDisabled) return NotFound();

        var result = await _postService.GetByIdAsync(id, ct);
        return result.Success ? Ok(result.Data) : NotFound(new { message = result.Message });
    }

    [HttpGet("by-slug/{seoUrl}")]
    [Authorize(Policy = "Permission:Posts.View")]
    public async Task<IActionResult> GetBySeoUrl(string seoUrl, CancellationToken ct)
    {
        if (FeatureDisabled) return NotFound();

        var result = await _postService.GetBySeoUrlAsync(seoUrl, ct);
        return result.Success ? Ok(result.Data) : NotFound(new { message = result.Message });
    }

    [HttpPost]
    [Authorize(Policy = "Permission:Posts.Add")]
    public async Task<IActionResult> Create([FromBody] CreatePostRequest request, CancellationToken ct)
    {
        if (FeatureDisabled) return NotFound();

        var result = await _postService.CreateAsync(request, ct);
        if (!result.Success || result.Data is null)
            return MapFailure(result.Message);

        return CreatedAtAction(nameof(GetById), new { id = result.Data.Id }, result.Data);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "Permission:Posts.Edit")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePostRequest request, CancellationToken ct)
    {
        if (FeatureDisabled) return NotFound();

        if (id != request.Id)
            return BadRequest(new { message = "Route id and request Id must match." });

        var result = await _postService.UpdateAsync(request, ct);
        return result.Success ? NoContent() : MapFailure(result.Message);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "Permission:Posts.Delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (FeatureDisabled) return NotFound();

        var result = await _postService.DeleteAsync(id, ct);
        return result.Success ? NoContent() : MapFailure(result.Message);
    }

    private IActionResult MapFailure(string? message) => message switch
    {
        "Access denied." => Forbid(),
        "Post not found." => NotFound(new { message }),
        _ => BadRequest(new { message })
    };
}
