using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities;

public class Parameter : AuditableEntity
{
    public int Id { get; set; }
    public string GroupKey { get; set; } = string.Empty;
    public string JsonValue { get; set; } = string.Empty;
}
