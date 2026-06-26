using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Web.Configuration;

namespace MSG.BlazorApp.Web.Components.Shared
{
    public partial class AppPageTitle
    {
        [Parameter] public string? Title { get; set; }

        private string _title => string.IsNullOrEmpty(Title)
            ? $"{AppOptions.Value.Name} {AppOptions.Value.Version}"
            : $"{Title} - {AppOptions.Value.Name} {AppOptions.Value.Version}";
    }
}