using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Auth;

public partial class Login
{
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private IAuthService AuthService { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IDataProtectionProvider DataProtectionProvider { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private IConfiguration Configuration { get; set; } = default!;
    [Inject] private IWebHostEnvironment Env { get; set; } = default!;

    private readonly LoginRequest _model = new();
    private bool _loading;
    private bool _showPassword;
    private bool _registerEnabled;

    [SupplyParameterFromQuery] private string? ReturnUrl { get; set; }
    [SupplyParameterFromQuery] private string? Error { get; set; }

    protected override void OnInitialized()
    {
        _registerEnabled = Configuration.GetValue<bool>("Features:EnableRegistration");
        if (Env.IsDevelopment())
        {
            _model.Email = Configuration["Seed:AdminEmail"] ?? string.Empty;
            _model.Password = Configuration["Seed:AdminPassword"] ?? string.Empty;
        }
    }

    private async Task HandleLogin()
    {
        _loading = true;
        try
        {
            var result = await AuthService.ValidateCredentialsAsync(_model);
            if (result.Success)
            {
                var protector = DataProtectionProvider.CreateProtector("LoginToken").ToTimeLimitedDataProtector();
                var token = protector.Protect($"{result.Data}:{_model.RememberMe}", DateTimeOffset.UtcNow.AddMinutes(2));
                await JS.InvokeVoidAsync("submitLoginForm", token, ReturnUrl ?? "/dashboard");
            }
            else
            {
                Notification.ShowError(result.Message ?? "Login failed.");
            }
        }
        catch
        {
            Notification.ShowError("An unexpected error occurred. Please try again.");
        }
        finally
        {
            _loading = false;
        }
    }
}
