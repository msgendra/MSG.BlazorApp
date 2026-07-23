using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities.LinkedIn;

public class LinkedInConnection : AuditableEntity
{
    public int Id { get; set; }
    public LinkedInConnectionType ConnectionType { get; set; }
    public string AuthorUrn { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string AccessTokenProtected { get; set; } = string.Empty;
    public string? RefreshTokenProtected { get; set; }
    public DateTimeOffset AccessTokenExpiresAt { get; set; }
    public DateTimeOffset? RefreshTokenExpiresAt { get; set; }
    public string Scopes { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
