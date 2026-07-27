using Hangfire;
using Hangfire.States;
using MSG.BlazorApp.Api.Extensions;
using MSG.BlazorApp.Application.Extensions;
using MSG.BlazorApp.Infrastructure.Extensions;
using MSG.BlazorApp.Infrastructure.Jobs;
using MSG.BlazorApp.Infrastructure.Logging;
using MSG.BlazorApp.Infrastructure.Security;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) =>
        configuration.ReadFrom.Configuration(context.Configuration)
                     .ReadFrom.Services(services)
                     .Enrich.FromLogContext());

    builder.Services.AddApplicationServices();
    builder.Services.AddLocalization();
    builder.Services.AddInfrastructureServices(builder.Configuration);
    builder.Services.AddApiServices(builder.Configuration);

    var app = builder.Build();

    GlobalJobFilters.Filters.Add(new LogFailedJobsFilter(app.Services.GetRequiredService<ILogger<LogFailedJobsFilter>>()));

    if (!app.Environment.IsDevelopment())
    {
        app.UseHsts();
    }

    app.UseCorrelationId();
    app.UseSecurityHeaders();
    app.UseExceptionHandler();
    app.UseHttpsRedirection();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.MapScalarApiReference();
    }

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();

    app.UseSerilogRequestLogging(options =>
    {
        options.GetLevel = (ctx, _, ex) =>
            ex is not null || ctx.Response.StatusCode >= 500
                ? LogEventLevel.Error
                : LogEventLevel.Debug;
    });

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
