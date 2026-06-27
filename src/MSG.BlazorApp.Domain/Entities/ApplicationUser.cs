using Microsoft.AspNetCore.Identity;
using MSG.BlazorApp.Domain.Interfaces;

namespace MSG.BlazorApp.Domain.Entities;

public class ApplicationUser : IdentityUser, IAuditableEntity
{
    [PersonalData]
    public string? FirstName { get; set; }

    [PersonalData]
    public string? LastName { get; set; }

    [PersonalData]
    public DateOnly? BirthDate { get; set; }

    [PersonalData]
    public string? Address { get; set; }

    [PersonalData]
    public string? ZipCode { get; set; }

    [PersonalData]
    public string? Country { get; set; }

    public string? Avatar { get; set; }

    public string? UserSettings { get; set; }

    public bool IsActive { get; set; } = true;

    public bool MustChangePassword { get; set; }

    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();
}
