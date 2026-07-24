using MSG.BlazorApp.Domain.Common;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Domain.Entities.Posts;

public class PostMultimedia : AuditableEntity
{
    public int Id { get; set; }
    public Guid PostId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string FileUrl { get; set; } = string.Empty;
    public MediaType MediaType { get; set; } = MediaType.Image;
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }

    public Post Post { get; set; } = null!;
}
