using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.LinkedIn;

public class CreateLinkedInPostRequest
{
    [Display(Name = "LinkedIn.Composer.CommentaryLabel")]
    public string Commentary { get; set; } = string.Empty;

    [Display(Name = "LinkedIn.Composer.ArticleUrlLabel")]
    public string? ArticleUrl { get; set; }

    public List<int> ConnectionIds { get; set; } = [];
    public string? ImageFileName { get; set; }
    public byte[]? ImageBytes { get; set; }
}
