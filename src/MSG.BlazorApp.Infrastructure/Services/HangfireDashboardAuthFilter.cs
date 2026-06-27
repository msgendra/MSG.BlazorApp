using Hangfire.Dashboard;
using Microsoft.AspNetCore.Http;

namespace MSG.BlazorApp.Infrastructure.Services;

public class HangfireDashboardAuthFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
        => AuthorizeHttpContext(context.GetHttpContext());

    internal static bool AuthorizeHttpContext(HttpContext httpContext)
        => httpContext.User.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole("Admin");
}
