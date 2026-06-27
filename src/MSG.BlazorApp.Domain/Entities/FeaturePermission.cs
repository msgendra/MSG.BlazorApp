using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities;

public class FeaturePermission : AuditableEntity
{
    public int Id { get; set; }
    public string RoleId { get; set; } = string.Empty;
    public string Feature { get; set; } = string.Empty;
    public bool CanView { get; set; }
    public bool CanAdd { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }

    public ApplicationRole Role { get; set; } = default!;
}
