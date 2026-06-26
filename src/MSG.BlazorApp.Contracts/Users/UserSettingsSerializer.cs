using System.Text.Json;
using System.Text.Json.Serialization;

namespace MSG.BlazorApp.Contracts.Users;

public static class UserSettingsSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(UserSettingsDto settings) =>
        JsonSerializer.Serialize(settings, Options);

    public static UserSettingsDto Deserialize(string? json)
    {
        if (json is null)
            return new UserSettingsDto();
        try
        {
            return JsonSerializer.Deserialize<UserSettingsDto>(json, Options) ?? new UserSettingsDto();
        }
        catch (JsonException)
        {
            return new UserSettingsDto();
        }
    }
}
