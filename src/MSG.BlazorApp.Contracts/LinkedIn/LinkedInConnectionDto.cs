namespace MSG.BlazorApp.Contracts.LinkedIn;

public class LinkedInConnectionDto
{
    public int Id { get; init; }
    public string ConnectionType { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public DateTimeOffset AccessTokenExpiresAt { get; init; }
    public string AuthorUrn { get; init; } = string.Empty;
}
