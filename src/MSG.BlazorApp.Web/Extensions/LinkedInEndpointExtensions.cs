using Microsoft.AspNetCore.Mvc;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Domain.Entities.LinkedIn;

namespace MSG.BlazorApp.Web.Extensions;

public static class LinkedInEndpointExtensions
{
    public static void MapLinkedInEndpoints(this WebApplication app)
    {
        app.MapGet("/linkedin/connect/{type}", async (
            string type,
            int? organizationId,
            ILinkedInConnectionService connectionService) =>
        {
            if (!Enum.TryParse<LinkedInConnectionType>(type, ignoreCase: true, out var connectionType))
                return Results.Redirect("/admin/linkedin/connections?error=1");

            if (connectionType == LinkedInConnectionType.Organization && organizationId is null)
                return Results.Redirect("/admin/linkedin/connections?error=1");

            var urlResult = await connectionService.BuildAuthorizeUrlAsync(connectionType, organizationId);
            return urlResult.Success
                ? Results.Redirect(urlResult.Data!)
                : Results.Redirect("/admin/linkedin/connections?error=1");
        }).RequireAuthorization("Permission:LinkedIn.Add");

        app.MapGet("/linkedin/callback", async (
            string? code,
            string? state,
            string? error,
            [FromQuery(Name = "error_description")] string? errorDescription,
            ILinkedInConnectionService connectionService,
            ILogger<Program> logger) =>
        {
            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
            {
                logger.LogWarning(
                    "LinkedIn OAuth callback returned no authorization code. error={Error} error_description={ErrorDescription}",
                    error, errorDescription);
                return Results.Redirect("/admin/linkedin/connections?error=1");
            }

            var result = await connectionService.HandleCallbackAsync(code, state);
            if (!result.Success)
            {
                logger.LogWarning("LinkedIn OAuth callback failed: {Message}", result.Message);
            }

            return Results.Redirect(result.Success
                ? "/admin/linkedin/connections?connected=1"
                : "/admin/linkedin/connections?error=1");
        }).RequireAuthorization("Permission:LinkedIn.Add");
    }
}
