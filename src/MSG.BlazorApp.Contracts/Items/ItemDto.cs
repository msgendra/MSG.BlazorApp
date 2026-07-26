namespace MSG.BlazorApp.Contracts.Items;

public class ItemDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public int CurrencyId { get; init; }
    public string CurrencyISO { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public bool IsCurrentlyActive { get; init; }
    public string? CoverImageUrl { get; init; }
    public IReadOnlyList<ItemMultimediaDto> Multimedia { get; init; } = [];
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
