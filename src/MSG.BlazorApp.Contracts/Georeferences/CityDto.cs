namespace MSG.BlazorApp.Contracts.Georeferences;

public class CityDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public int ProvinceId { get; init; }
    public string ProvinceName { get; init; } = string.Empty;
    public int CountryId { get; init; }
    public string CountryName { get; init; } = string.Empty;
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public string? PostalCodePattern { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
