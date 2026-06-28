namespace MSG.BlazorApp.Contracts.Currencies;

public class CurrencyDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string ISO { get; init; } = string.Empty;
    public bool IsEnabled { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
