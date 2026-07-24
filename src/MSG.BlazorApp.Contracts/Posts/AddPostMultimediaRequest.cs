using System.ComponentModel.DataAnnotations;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Contracts.Posts;

public class AddPostMultimediaRequest
{
    public Guid PostId { get; set; }

    [Display(Name = "PostMultimedia.FieldName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "PostMultimedia.FieldDescription")]
    public string? Description { get; set; }

    [Display(Name = "PostMultimedia.FieldFileUrl")]
    public string FileUrl { get; set; } = string.Empty;

    public MediaType MediaType { get; set; } = MediaType.Image;
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }
}
