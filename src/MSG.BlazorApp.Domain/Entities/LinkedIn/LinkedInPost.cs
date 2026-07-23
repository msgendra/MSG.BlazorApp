using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities.LinkedIn;

public class LinkedInPost : AuditableEntity
{
    public int Id { get; set; }
    public int LinkedInConnectionId { get; set; }
    public LinkedInConnection LinkedInConnection { get; set; } = default!;
    public string Commentary { get; set; } = string.Empty;
    public string? ArticleUrl { get; set; }
    public string? ImagePath { get; set; }
    public string? LinkedInPostUrn { get; set; }
    public LinkedInPostStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset PublishedAt { get; set; }
}
