namespace MSG.BlazorApp.Contracts.Users;

public class UpdateProfileRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Address { get; set; }
    public string? ZipCode { get; set; }
    public string? Country { get; set; }
}
