using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities;

public class Country : AuditableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ISO2 { get; set; } = string.Empty;
    public string ISO3 { get; set; } = string.Empty;
    public string ISONumeric { get; set; } = string.Empty;
    public string? PhonePrefix { get; set; }
    public bool IsEnabled { get; set; } = true;
}
