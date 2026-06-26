using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Web.Components.Pages.Auth;

public partial class ForgotPassword
{
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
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
