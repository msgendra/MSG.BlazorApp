namespace MSG.BlazorApp.Contracts.Audit;

public class LogEntryDto
{
    public DateTimeOffset Timestamp { get; init; }
    public string Level { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string? Exception { get; init; }
    public string FileName { get; init; } = string.Empty;

    public bool HasException => !string.IsNullOrWhiteSpace(Exception);
}
