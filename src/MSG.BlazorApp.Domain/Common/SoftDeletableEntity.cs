using MSG.BlazorApp.Domain.Interfaces;

namespace MSG.BlazorApp.Domain.Common;

public abstract class SoftDeletableEntity : AuditableEntity, ISoftDeletableEntity
{
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
}
