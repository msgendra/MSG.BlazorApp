namespace MSG.BlazorApp.Contracts.LinkedIn;

public class LinkedInPostDto
{
    public int Id { get; init; }
    public int LinkedInConnectionId { get; init; }
    public string ConnectionDisplayName { get; init; } = string.Empty;
    public string Commentary { get; init; } = string.Empty;
    public string? ArticleUrl { get; init; }
    public string? ImagePath { get; init; }
    public string? LinkedInPostUrn { get; init; }
    public string LinkedInPostUrl { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? ErrorMessage { get; init; }
    public DateTimeOffset PublishedAt { get; init; }
}
