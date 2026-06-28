namespace MSG.BlazorApp.Contracts.Georeferences;

public class CountryDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string ISO2 { get; init; } = string.Empty;
    public string ISO3 { get; init; } = string.Empty;
    public string ISONumeric { get; init; } = string.Empty;
    public string? PhonePrefix { get; init; }
    public bool IsEnabled { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
