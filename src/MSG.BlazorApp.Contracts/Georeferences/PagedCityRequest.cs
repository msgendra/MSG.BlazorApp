namespace MSG.BlazorApp.Contracts.Georeferences;

public class PagedCityRequest
{
    public int Page { get; set; }
    public int PageSize { get; set; } = 25;
    public string? SortLabel { get; set; }
    public bool SortAscending { get; set; } = true;
    public string? Search { get; set; }
    public int? ProvinceId { get; set; }
    public int? CountryId { get; set; }
}
