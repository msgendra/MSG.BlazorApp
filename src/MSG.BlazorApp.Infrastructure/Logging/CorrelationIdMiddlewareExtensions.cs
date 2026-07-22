using Microsoft.AspNetCore.Builder;
using Serilog.Context;

namespace MSG.BlazorApp.Infrastructure.Logging;

public static class CorrelationIdMiddlewareExtensions
{
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            using (LogContext.PushProperty("CorrelationId", context.TraceIdentifier))
            {
                await next();
            }
        });
}
