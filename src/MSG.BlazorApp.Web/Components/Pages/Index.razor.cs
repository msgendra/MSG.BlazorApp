using Microsoft.AspNetCore.Components;

namespace MSG.BlazorApp.Web.Components.Pages;

public partial class Index
{
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    protected override void OnInitialized()
    {
        Navigation.NavigateTo("/dashboard", replace: true);
    }
}
