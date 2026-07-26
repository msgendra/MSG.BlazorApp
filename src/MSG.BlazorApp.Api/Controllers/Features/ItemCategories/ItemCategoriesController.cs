using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.ItemCategories;

namespace MSG.BlazorApp.Api.Controllers.Features.ItemCategories;

[ApiController]
[Route("api/item-categories")]
public class ItemCategoriesController : ControllerBase
{
    private readonly IItemCategoryService _itemCategoryService;

    public ItemCategoriesController(IItemCategoryService itemCategoryService)
    {
        _itemCategoryService = itemCategoryService;
    }

    [HttpGet]
    [Authorize(Policy = "Permission:ItemCategories.View")]
    public async Task<IActionResult> GetPaged([FromQuery] PagedItemCategoryRequest request, CancellationToken ct)
    {
        var result = await _itemCategoryService.GetPagedAsync(request, ct);
        return result.Success ? Ok(result.Data) : BadRequest(new { message = result.Message });
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = "Permission:ItemCategories.View")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var result = await _itemCategoryService.GetByIdAsync(id, ct);
        return result.Success ? Ok(result.Data) : NotFound(new { message = result.Message });
    }

    [HttpPost]
    [Authorize(Policy = "Permission:ItemCategories.Add")]
    public async Task<IActionResult> Create([FromBody] CreateItemCategoryRequest request, CancellationToken ct)
    {
        var result = await _itemCategoryService.CreateAsync(request, ct);
        if (!result.Success || result.Data is null)
            return MapFailure(result.Message);

        return CreatedAtAction(nameof(GetById), new { id = result.Data.Id }, result.Data);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = "Permission:ItemCategories.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateItemCategoryRequest request, CancellationToken ct)
    {
        if (id != request.Id)
            return BadRequest(new { message = "Route id and request Id must match." });

        var result = await _itemCategoryService.UpdateAsync(request, ct);
        return result.Success ? NoContent() : MapFailure(result.Message);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = "Permission:ItemCategories.Delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await _itemCategoryService.DeleteAsync(id, ct);
        return result.Success ? NoContent() : MapFailure(result.Message);
    }

    private IActionResult MapFailure(string? message) => message switch
    {
        "Access denied." => Forbid(),
        "Category not found." => NotFound(new { message }),
        "Cannot delete a category that has related items." => Conflict(new { message }),
        _ => BadRequest(new { message })
    };
}
