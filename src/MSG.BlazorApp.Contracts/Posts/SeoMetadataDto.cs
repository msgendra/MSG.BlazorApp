namespace MSG.BlazorApp.Contracts.Posts;

public class SeoMetadataDto
{
    public string MetaTitle { get; init; } = string.Empty;
    public string MetaDescription { get; init; } = string.Empty;
    public string MetaKeywords { get; init; } = string.Empty;
    public string CanonicalUrl { get; init; } = string.Empty;
    public string OgImageUrl { get; init; } = string.Empty;
}
