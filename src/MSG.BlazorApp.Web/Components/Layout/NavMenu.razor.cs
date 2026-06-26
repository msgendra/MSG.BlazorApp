using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Contracts.Localization;

namespace MSG.BlazorApp.Web.Components.Layout;

public partial class NavMenu
{
    [Inject] private IStringLocalizer<SharedResource> L { get; set; } = default!;
}
