using System.Text.Json;

namespace MSG.BlazorApp.Contracts.Audit;

public class AuditLogDto
{
    public long Id { get; init; }
    public string TableName { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public DateTimeOffset Timestamp { get; init; }
    public string? UserDisplay { get; init; }
    public string? EntityId { get; init; }
    public string? OldValues { get; init; }
    public string? NewValues { get; init; }
    public int ChangedPropertiesCount { get; init; }

    public Dictionary<string, JsonElement>? GetParsedOldValues() =>
        ParseJson(OldValues);

    public Dictionary<string, JsonElement>? GetParsedNewValues() =>
        ParseJson(NewValues);

    private static Dictionary<string, JsonElement>? ParseJson(string? json)
    {
        if (json is null) return null;
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
        }
        catch
        {
            return null;
        }
    }
}
