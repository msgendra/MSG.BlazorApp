using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Auth;

public class LoginRequest
{
    [Display(Name = "Common.Email")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Common.Password")]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }
}
