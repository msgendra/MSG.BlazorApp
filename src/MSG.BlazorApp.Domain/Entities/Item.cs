using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities;

public class Item : SoftDeletableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int CurrencyId { get; set; }
    public decimal Price { get; set; }
    public int CategoryId { get; set; }
    public bool IsActive { get; set; } = true;

    public Currency Currency { get; set; } = default!;
    public ItemCategory Category { get; set; } = default!;
    public ICollection<ItemMultimedia> Multimedia { get; set; } = [];
}
