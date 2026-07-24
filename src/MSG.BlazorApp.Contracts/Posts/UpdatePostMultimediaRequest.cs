using System.ComponentModel.DataAnnotations;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Contracts.Posts;

public class UpdatePostMultimediaRequest
{
    public int Id { get; set; }

    [Display(Name = "PostMultimedia.FieldName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "PostMultimedia.FieldDescription")]
    public string? Description { get; set; }

    public MediaType MediaType { get; set; } = MediaType.Image;
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }
}
