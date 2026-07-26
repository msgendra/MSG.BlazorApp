using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Items;

namespace MSG.BlazorApp.Api.Controllers.Features.Items;

[ApiController]
[Route("api/items")]
public class ItemsController : ControllerBase
{
    private readonly IItemService _itemService;

    public ItemsController(IItemService itemService)
    {
        _itemService = itemService;
    }

    [HttpGet]
    [Authorize(Policy = "Permission:Items.View")]
    public async Task<IActionResult> GetPaged([FromQuery] PagedItemRequest request, CancellationToken ct)
    {
        var result = await _itemService.GetPagedAsync(request, ct);
        return result.Success ? Ok(result.Data) : BadRequest(new { message = result.Message });
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = "Permission:Items.View")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var result = await _itemService.GetByIdAsync(id, ct);
        return result.Success ? Ok(result.Data) : NotFound(new { message = result.Message });
    }

    [HttpPost]
    [Authorize(Policy = "Permission:Items.Add")]
    public async Task<IActionResult> Create([FromBody] CreateItemRequest request, CancellationToken ct)
    {
        var result = await _itemService.CreateAsync(request, ct);
        if (!result.Success || result.Data is null)
            return MapFailure(result.Message);

        return CreatedAtAction(nameof(GetById), new { id = result.Data.Id }, result.Data);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = "Permission:Items.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateItemRequest request, CancellationToken ct)
    {
        if (id != request.Id)
            return BadRequest(new { message = "Route id and request Id must match." });

        var result = await _itemService.UpdateAsync(request, ct);
        return result.Success ? NoContent() : MapFailure(result.Message);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = "Permission:Items.Delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await _itemService.DeleteAsync(id, ct);
        return result.Success ? NoContent() : MapFailure(result.Message);
    }

    private IActionResult MapFailure(string? message) => message switch
    {
        "Access denied." => Forbid(),
        "Item not found." => NotFound(new { message }),
        _ => BadRequest(new { message })
    };
}
