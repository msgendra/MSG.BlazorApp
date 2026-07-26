using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.ItemCategories;

public class UpdateItemCategoryRequest
{
    public int Id { get; set; }

    [Display(Name = "ItemCategories.Name")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "ItemCategories.Description")]
    public string? Description { get; set; }

    [Display(Name = "ItemCategories.ImageUrl")]
    public string? ImageUrl { get; set; }

    public bool IsActive { get; set; } = true;
}
