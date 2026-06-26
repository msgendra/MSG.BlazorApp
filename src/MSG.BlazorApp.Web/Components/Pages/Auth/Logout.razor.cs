using Microsoft.AspNetCore.Components;
using MSG.BlazorApp.Application.Interfaces;

namespace MSG.BlazorApp.Web.Components.Pages.Auth;

public partial class Logout
{
    [Inject] private IAuthService AuthService { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        await AuthService.LogoutAsync();
        Navigation.NavigateTo("/login", forceLoad: true);
    }
}
