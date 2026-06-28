using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Georeferences;

public class UpdateCountryRequest
{
    public int Id { get; set; }

    [Display(Name = "Georeferences.CountryName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Georeferences.CountryISO2")]
    public string ISO2 { get; set; } = string.Empty;

    [Display(Name = "Georeferences.CountryISO3")]
    public string ISO3 { get; set; } = string.Empty;

    [Display(Name = "Georeferences.CountryISONumeric")]
    public string ISONumeric { get; set; } = string.Empty;

    [Display(Name = "Georeferences.PhonePrefix")]
    public string? PhonePrefix { get; set; }

    public bool IsEnabled { get; set; } = true;
}
