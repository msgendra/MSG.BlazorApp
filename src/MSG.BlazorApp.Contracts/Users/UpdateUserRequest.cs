using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Users;

public class UpdateUserRequest
{
    public string Id { get; set; } = string.Empty;

    [Display(Name = "Common.FirstName")]
    public string FirstName { get; set; } = string.Empty;

    [Display(Name = "Common.LastName")]
    public string LastName { get; set; } = string.Empty;

    [Display(Name = "Common.Email")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Common.Address")]
    public string? Address { get; set; }

    [Display(Name = "Common.ZipCode")]
    public string? ZipCode { get; set; }

    [Display(Name = "Common.Country")]
    public string? Country { get; set; }

    public DateOnly? BirthDate { get; set; }
    public bool IsActive { get; set; }

    [Display(Name = "Common.Role")]
    public string Role { get; set; } = "User";

    /// <summary>The target user's current role before this update. Set by the edit dialog on load.
    /// Used by the validator to check role hierarchy without a DB round-trip.</summary>
    public string TargetUserCurrentRole { get; set; } = string.Empty;
}
