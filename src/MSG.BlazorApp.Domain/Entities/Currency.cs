using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities;

public class Currency : AuditableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ISO { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
}
