namespace MSG.BlazorApp.Contracts.LinkedIn;

public class LinkedInCredentialDto
{
    public string ConnectionType { get; init; } = string.Empty;
    public string ClientId { get; init; } = string.Empty;
    public bool HasClientSecret { get; init; }
}
