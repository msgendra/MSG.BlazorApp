using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities.LinkedIn;

public class LinkedInCredential : AuditableEntity
{
    public int Id { get; set; }
    public LinkedInConnectionType ConnectionType { get; set; }
    public string ClientId { get; set; } = string.Empty;
    public string? ClientSecretProtected { get; set; }
}
