using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Georeferences;

public class UpdateProvinceRequest
{
    public int Id { get; set; }

    [Display(Name = "Georeferences.ProvinceName")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Georeferences.CountryId")]
    public int CountryId { get; set; }
}
