namespace MSG.BlazorApp.Contracts.Users;

public class ProfileDto
{
    public string Id { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public string? PhoneNumber { get; init; }
    public DateOnly? BirthDate { get; init; }
    public string? Address { get; init; }
    public string? ZipCode { get; init; }
    public string? Country { get; init; }
    public string? Avatar { get; init; }
    public bool IsActive { get; init; }
    public IReadOnlyList<string> Roles { get; init; } = [];
    public DateTime CreatedAt { get; init; }
    public UserSettingsDto? Settings { get; init; }
    public string FullName => $"{FirstName} {LastName}".Trim();
}
