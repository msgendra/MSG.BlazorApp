using MSG.BlazorApp.Domain.Common;

namespace MSG.BlazorApp.Domain.Entities;

public class City : AuditableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int ProvinceId { get; set; }
    public Province Province { get; set; } = default!;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? PostalCodePattern { get; set; }
}
