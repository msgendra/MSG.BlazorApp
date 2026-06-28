using System.ComponentModel.DataAnnotations;
using MSG.BlazorApp.Domain.Enums;

namespace MSG.BlazorApp.Contracts.Items;

public class UpdateItemMultimediaRequest
{
    public int Id { get; set; }

    [Display(Name = "ItemMultimedia.FieldName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "ItemMultimedia.FieldDescription")]
    public string? Description { get; set; }

    public MediaType MediaType { get; set; } = MediaType.Image;
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }
}
