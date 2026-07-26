using Microsoft.AspNetCore.Components;

namespace MSG.BlazorApp.Web.Components.Layout;

public partial class PublicLayout
{
    [Inject] private IWebHostEnvironment Env { get; set; } = default!;

    private bool ShowLoginLink => Env.IsDevelopment();
}
