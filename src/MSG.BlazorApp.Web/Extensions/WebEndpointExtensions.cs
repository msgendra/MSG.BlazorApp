using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Domain.Entities;

namespace MSG.BlazorApp.Web.Extensions;

public static class WebEndpointExtensions
{
    public static WebApplication MapWebEndpoints(this WebApplication app)
    {
        app.MapAuthEndpoints();

        if (app.Configuration.GetValue<bool>("Features:LinkedInEnabled"))
        {
            app.MapLinkedInEndpoints();
        }

        var locOptions = new RequestLocalizationOptions()
            .SetDefaultCulture(SupportedCultures.Default)
            .AddSupportedCultures(SupportedCultures.All)
            .AddSupportedUICultures(SupportedCultures.All);

        locOptions.RequestCultureProviders.Clear();
        locOptions.RequestCultureProviders.Add(new CookieRequestCultureProvider());

        app.UseRequestLocalization(locOptions);

        app.MapRazorComponents<MSG.BlazorApp.Web.Components.App>()
            .AddInteractiveServerRenderMode()
            .CacheOutput("PostsPublic");
        return app;
    }

    // "//evil.com" or "/\evil.com" also pass a naive StartsWith('/') check but browsers treat
    // them as protocol-relative URLs, redirecting off-site after a real, trusted login.
    internal static bool IsSafeLocalReturnUrl(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl)
        && returnUrl.StartsWith('/')
        && !returnUrl.StartsWith("//")
        && !returnUrl.StartsWith("/\\");

    private static void MapAuthEndpoints(this WebApplication app)
    {
        app.MapGet("/logout", async (SignInManager<ApplicationUser> signInManager) =>
        {
            await signInManager.SignOutAsync();
            return Results.Redirect("/login");
        }).RequireAuthorization();

        app.MapGet("/account/refresh-auth", async (
            string? returnUrl,
            HttpContext context,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager) =>
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Results.Redirect("/login");

            var user = await userManager.FindByIdAsync(userId);
            if (user is null) return Results.Redirect("/login");

            await signInManager.RefreshSignInAsync(user);

            return Results.Redirect(IsSafeLocalReturnUrl(returnUrl) ? returnUrl! : "/");
        }).RequireAuthorization();

        app.MapPost("/auth/perform-login", async (
            [FromForm] string token,
            [FromForm] string? returnUrl,
            IDataProtectionProvider dataProtectionProvider,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager) =>
        {
            try
            {
                var protector = dataProtectionProvider.CreateProtector("LoginToken").ToTimeLimitedDataProtector();
                var payload = protector.Unprotect(token, out _);
                var colonIdx = payload.IndexOf(':');
                var userId = colonIdx >= 0 ? payload[..colonIdx] : payload;
                var persistent = colonIdx >= 0 && bool.TryParse(payload[(colonIdx + 1)..], out var r) && r;

                var user = await userManager.FindByIdAsync(userId);
                if (user is null || !user.IsActive)
                    return Results.Redirect("/login?error=1");

                await signInManager.SignInAsync(user, isPersistent: persistent);

                return Results.Redirect(IsSafeLocalReturnUrl(returnUrl) ? returnUrl! : "/dashboard");
            }
            catch
            {
                return Results.Redirect("/login?error=1");
            }
        }).DisableAntiforgery();
    }
}
