using MSG.BlazorApp.Domain.Common;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Domain.Entities;

public class ItemMultimedia : AuditableEntity
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string FileUrl { get; set; } = string.Empty;
    public MediaType MediaType { get; set; } = MediaType.Image;
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }

    public Item Item { get; set; } = default!;
}
