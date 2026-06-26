using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Auth;

public class ResetPasswordRequest
{
    [Display(Name = "Common.Email")]
    public string Email { get; set; } = string.Empty;

    public string Token { get; set; } = string.Empty;

    [Display(Name = "Profile.NewPassword")]
    public string NewPassword { get; set; } = string.Empty;

    [Display(Name = "Common.ConfirmPassword")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
