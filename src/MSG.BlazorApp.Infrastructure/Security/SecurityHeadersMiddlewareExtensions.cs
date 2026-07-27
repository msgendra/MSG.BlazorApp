using Microsoft.AspNetCore.Builder;

namespace MSG.BlazorApp.Infrastructure.Security;

public static class SecurityHeadersMiddlewareExtensions
{
    // script-src/style-src need 'unsafe-inline': Blazor's own App.razor has inline <script>
    // blocks (blazorCulture/login JS interop) and MudBlazor injects inline <style> for
    // dynamic theming/positioning -- a stricter nonce-based CSP would need dedicated,
    // browser-verified implementation. object-src/frame-ancestors/base-uri need no such
    // relaxation and close off plugin-based exploitation, clickjacking, and base-tag
    // injection unconditionally.
    private const string ContentSecurityPolicy =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline'; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: https:; " +
        "font-src 'self' data:; " +
        "connect-src 'self' ws: wss:; " +
        "object-src 'none'; " +
        "frame-ancestors 'none'; " +
        "base-uri 'self'";

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Content-Security-Policy"] = ContentSecurityPolicy;
            await next();
        });
}
