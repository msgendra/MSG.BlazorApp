using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Georeferences;

public class UpdateCityRequest
{
    public int Id { get; set; }

    [Display(Name = "Georeferences.CityName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Georeferences.ProvinceId")]
    public int ProvinceId { get; set; }

    [Display(Name = "Georeferences.Latitude")]
    public decimal? Latitude { get; set; }

    [Display(Name = "Georeferences.Longitude")]
    public decimal? Longitude { get; set; }

    [Display(Name = "Georeferences.PostalCodePattern")]
    public string? PostalCodePattern { get; set; }
}
