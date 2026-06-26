using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Users;

public class UpdateProfileRequest
{
    [Display(Name = "Common.FirstName")]
    public string FirstName { get; set; } = string.Empty;

    [Display(Name = "Common.LastName")]
    public string LastName { get; set; } = string.Empty;

    [Display(Name = "Profile.PhoneNumber")]
    public string? PhoneNumber { get; set; }

    [Display(Name = "Profile.BirthDate")]
    public DateOnly? BirthDate { get; set; }

    [Display(Name = "Common.Address")]
    public string? Address { get; set; }

    [Display(Name = "Common.ZipCode")]
    public string? ZipCode { get; set; }

    [Display(Name = "Common.Country")]
    public string? Country { get; set; }
}
