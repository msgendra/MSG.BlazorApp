using MSG.BlazorApp.Contracts.Common;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Contracts.Items;

public class ItemMultimediaDto : IMultimediaItem
{
    public int Id { get; init; }
    public int ItemId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string FileUrl { get; init; } = string.Empty;
    public MediaType MediaType { get; init; }
    public int DisplayOrder { get; init; }
    public bool IsPrimary { get; init; }
}
