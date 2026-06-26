using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;

namespace MSG.BlazorApp.Web.Components.Pages.Auth;

public partial class ForgotPassword
{
    [Inject] private IAuthService AuthService { get; set; } = default!;

    private readonly ForgotPasswordRequest _model = new();
    private bool _loading;
    private bool _submitted;

    private async Task HandleSubmit()
    {
        _loading = true;
        await AuthService.ForgotPasswordAsync(_model);
        _loading = false;
        _submitted = true;
    }
}
