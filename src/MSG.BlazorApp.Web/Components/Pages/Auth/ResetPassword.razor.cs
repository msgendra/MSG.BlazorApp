using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Auth;

public partial class ResetPassword
{
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private IAuthService AuthService { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;

    private readonly ResetPasswordRequest _model = new();
    private bool _loading;

    [SupplyParameterFromQuery] private string? Email { get; set; }
    [SupplyParameterFromQuery] private string? Token { get; set; }

    protected override void OnParametersSet()
    {
        _model.Email = Email ?? string.Empty;
        _model.Token = Token ?? string.Empty;
    }

    private async Task HandleReset()
    {
        _loading = true;
        var result = await AuthService.ResetPasswordAsync(_model);
        _loading = false;

        if (result.Success)
        {
            Notification.ShowSuccess("Password reset successfully.");
            Navigation.NavigateTo("/login");
        }
        else
        {
            Notification.ShowError(result.Message ?? "Reset failed.");
        }
    }
}
