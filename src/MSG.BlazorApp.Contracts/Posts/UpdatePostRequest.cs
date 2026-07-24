using System.ComponentModel.DataAnnotations;
using MSG.BlazorApp.Domain.Entities.Posts;

namespace MSG.BlazorApp.Contracts.Posts;

public class UpdatePostRequest
{
    public Guid Id { get; set; }

    [Display(Name = "Posts.FieldTitle")]
    public string Title { get; set; } = string.Empty;

    [Display(Name = "Posts.FieldSeoUrl")]
    public string SeoUrl { get; set; } = string.Empty;

    [Display(Name = "Posts.FieldShortDescription")]
    public string ShortDescription { get; set; } = string.Empty;

    public string ContentHtml { get; set; } = string.Empty;

    public PostStatus Status { get; set; } = PostStatus.Draft;
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }

    [Display(Name = "Posts.FieldAuthor")]
    public string Author { get; set; } = string.Empty;

    [Display(Name = "Posts.FieldLanguage")]
    public string Language { get; set; } = "es";

    public string? SelectedTemplateId { get; set; }

    public string MetaTitle { get; set; } = string.Empty;
    public string MetaDescription { get; set; } = string.Empty;
    public string MetaKeywords { get; set; } = string.Empty;
    public string CanonicalUrl { get; set; } = string.Empty;
    public string OgImageUrl { get; set; } = string.Empty;
}
