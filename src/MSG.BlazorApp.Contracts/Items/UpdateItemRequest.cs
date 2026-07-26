using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Items;

public class UpdateItemRequest
{
    public int Id { get; set; }

    [Display(Name = "Items.FieldName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Items.FieldDescription")]
    public string? Description { get; set; }

    [Display(Name = "Items.FieldCurrency")]
    public int CurrencyId { get; set; }

    [Display(Name = "Items.FieldPrice")]
    public decimal Price { get; set; }

    [Display(Name = "Items.FieldCategory")]
    public int CategoryId { get; set; }

    public bool IsActive { get; set; } = true;
}
