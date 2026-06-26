using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Contracts.Auth;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Web.Services;

namespace MSG.BlazorApp.Web.Components.Pages.Auth;

public partial class Register
{
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private IAuthService AuthService { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private INotificationService Notification { get; set; } = default!;
    [Inject] private IConfiguration Configuration { get; set; } = default!;

    private readonly RegisterRequest _model = new();
    private bool _loading;

    protected override void OnInitialized()
    {
        if (!Configuration.GetValue<bool>("Features:EnableRegistration"))
            Navigation.NavigateTo("/login", replace: true);
    }

    private async Task HandleRegister()
    {
        _loading = true;
        var result = await AuthService.RegisterAsync(_model);
        _loading = false;

        if (result.Success)
        {
            Notification.ShowSuccess(result.Message ?? "Registered!");
            Navigation.NavigateTo("/login");
        }
        else
        {
            Notification.ShowErrors(result.Errors, result.Message ?? "Registration failed.");
        }
    }
}
