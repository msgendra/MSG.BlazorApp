namespace MSG.BlazorApp.Application.Authorization;

/// <summary>
/// Defines the role hierarchy levels for authorization decisions.
/// Higher level = more authority:
///   Admin (3) → can manage anyone
///   Manager (2) → can manage User, cannot manage Admin
///   User (1) → cannot manage Manager or Admin
/// </summary>
public static class UserRoleLevel
{
    private static readonly Dictionary<string, int> RoleLevels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Admin"] = 3,
        ["Manager"] = 2,
        ["User"] = 1
    };

    /// <summary>Returns the highest hierarchy level from the given roles (0 if none match).</summary>
    public static int GetLevel(IEnumerable<string> roles)
    {
        var maxLevel = 0;
        foreach (var role in roles)
        {
            if (RoleLevels.TryGetValue(role, out var level) && level > maxLevel)
                maxLevel = level;
        }
        return maxLevel;
    }
}
