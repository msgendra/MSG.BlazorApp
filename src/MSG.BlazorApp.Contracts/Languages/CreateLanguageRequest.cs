using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Languages;

public class CreateLanguageRequest
{
    [Display(Name = "Languages.FieldName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Languages.FieldCode")]
    public string Code { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;
}
