using System.ComponentModel.DataAnnotations;
using System.Reflection;
using FluentValidation;
using Hangfire;
using Hangfire.Dashboard;
using Hangfire.States;
using Microsoft.Extensions.Localization;
using MSG.BlazorApp.Application.Extensions;
using MSG.BlazorApp.Contracts.Localization;
using MSG.BlazorApp.Infrastructure.Extensions;
using MSG.BlazorApp.Infrastructure.Jobs;
using MSG.BlazorApp.Infrastructure.Logging;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Security;
using MSG.BlazorApp.Infrastructure.Services;
using MSG.BlazorApp.Web.Extensions;
using MSG.BlazorApp.Web.Routing;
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

    builder.AddWebServices();
    builder.Services.AddApplicationServices();
    builder.Services.AddInfrastructureServices(builder.Configuration);

    var app = builder.Build();

    var localizerFactory = app.Services.GetRequiredService<IStringLocalizerFactory>();
    ValidatorOptions.Global.DisplayNameResolver = (_, member, _) =>
    {
        if (member == null) return null;
        var key = member.GetCustomAttribute<DisplayAttribute>()?.GetName();
        if (key == null) return null;
        var result = localizerFactory.Create(typeof(SharedResource))[key];
        return result.ResourceNotFound ? null : result.Value;
    };

    using (var scope = app.Services.CreateScope())
    {
        var seeder = scope.ServiceProvider.GetRequiredService<SeedDataService>();
        await seeder.SeedAsync();
    }

    var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();
    RecurringJobsSetup.RegisterAll(recurringJobs, app.Configuration);

    GlobalJobFilters.Filters.Add(new LogFailedJobsFilter(app.Services.GetRequiredService<ILogger<LogFailedJobsFilter>>()));

    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Error");
        app.UseHsts();
        app.UseHttpsRedirection();
    }

    app.UseCorrelationId();
    app.UseSecurityHeaders();
    app.UseStaticFiles();
    app.UseAuthentication();
    app.UseAuthorization();
    app.Use(async (context, next) =>
    {
        context.Response.OnStarting(() =>
        {
            if (PublicPostsRoute.Matches(context.Request.Path) || PublicItemsRoute.IsCacheable(context.Request.Path))
            {
                context.Response.Headers.Remove("Set-Cookie");
            }
            return Task.CompletedTask;
        });
        await next();
    });
    app.UseOutputCache();
    app.UseHangfireDashboard("/jobs", new DashboardOptions
    {
        DashboardTitle = "MSG Admin — Background Jobs",
        Authorization = new[] { new HangfireDashboardAuthFilter() },
        IsReadOnlyFunc = context =>
            !context.GetHttpContext().User.IsInRole("Admin")
    });
    app.UseAntiforgery();
    app.UseSerilogRequestLogging(options =>
    {
        options.GetLevel = (ctx, _, ex) =>
            ex is not null || ctx.Response.StatusCode >= 500
                ? LogEventLevel.Error
                : LogEventLevel.Debug;
    });

    app.MapWebEndpoints();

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
