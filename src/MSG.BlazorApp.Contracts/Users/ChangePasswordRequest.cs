using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Users;

public class ChangePasswordRequest
{
    [Display(Name = "Profile.CurrentPassword")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Display(Name = "Profile.NewPassword")]
    public string NewPassword { get; set; } = string.Empty;

    [Display(Name = "Profile.ConfirmNewPassword")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}
