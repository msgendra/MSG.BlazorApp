using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Web.Components.Layout;

public partial class NavMenu
{
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
    [Inject] private IConfiguration Configuration { get; set; } = default!;

    private bool LinkedInEnabled => Configuration.GetValue<bool>("Features:LinkedInEnabled");
    private bool PostsEnabled => Configuration.GetValue<bool>("Features:PostsEnabled");
}
