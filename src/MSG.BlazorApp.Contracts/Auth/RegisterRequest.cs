using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Auth;

public class RegisterRequest
{
    [Display(Name = "Common.FirstName")]
    public string FirstName { get; set; } = string.Empty;

    [Display(Name = "Common.LastName")]
    public string LastName { get; set; } = string.Empty;

    [Display(Name = "Common.Email")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Common.Password")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Common.ConfirmPassword")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
