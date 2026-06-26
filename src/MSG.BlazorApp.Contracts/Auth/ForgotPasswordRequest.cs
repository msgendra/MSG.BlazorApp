using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Auth;

public class ForgotPasswordRequest
{
    [Display(Name = "Common.Email")]
    public string Email { get; set; } = string.Empty;
}
