using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Currencies;

public class CreateCurrencyRequest
{
    [Display(Name = "Currencies.FieldName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Currencies.FieldISO")]
    public string ISO { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;
}
