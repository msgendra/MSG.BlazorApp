namespace MSG.BlazorApp.Application.Interfaces;

public interface ICurrentUserService
{
    string? UserId { get; }
    string? UserName { get; }
    bool IsAuthenticated { get; }
    bool IsAdmin { get; }
    bool HasPermission(string permission);
    /// <summary>Returns the current user's roles from claims (no DB round-trip).</summary>
    IReadOnlyList<string> Roles { get; }
}
