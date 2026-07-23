using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;

namespace MSG.BlazorApp.Web.Extensions;

public static class LinkedInEndpointExtensions
{
    public static void MapLinkedInEndpoints(this WebApplication app)
    {
        app.MapGet("/linkedin/connect/{type}", (
            string type,
            int? organizationId,
            ILinkedInConnectionService connectionService) =>
        {
            if (!Enum.TryParse<LinkedInConnectionType>(type, ignoreCase: true, out var connectionType))
                return Results.Redirect("/admin/linkedin/connections?error=1");

            if (connectionType == LinkedInConnectionType.Organization && organizationId is null)
                return Results.Redirect("/admin/linkedin/connections?error=1");

            var url = connectionService.BuildAuthorizeUrl(connectionType, organizationId);
            return Results.Redirect(url);
        }).RequireAuthorization("Permission:LinkedIn.Add");

        app.MapGet("/linkedin/callback", async (
            string? code,
            string? state,
            ILinkedInConnectionService connectionService) =>
        {
            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
                return Results.Redirect("/admin/linkedin/connections?error=1");

            var result = await connectionService.HandleCallbackAsync(code, state);
            return Results.Redirect(result.Success
                ? "/admin/linkedin/connections?connected=1"
                : "/admin/linkedin/connections?error=1");
        }).RequireAuthorization("Permission:LinkedIn.Add");
    }
}
