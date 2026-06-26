using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MSG.BlazorApp.Web.Services;
using MSG.BlazorApp.Application.Extensions;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Extensions;
using MSG.BlazorApp.Infrastructure.Persistence;
using MudBlazor;
using MudBlazor.Services;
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

    builder.Services.AddRazorComponents()
        .AddInteractiveServerComponents();

    builder.Services.AddCascadingAuthenticationState();
    builder.Services.AddHttpContextAccessor();
    var snackbar = builder.Configuration.GetSection("MudBlazor:Snackbar");
    builder.Services.AddMudServices(config =>
    {
        config.SnackbarConfiguration.PositionClass = snackbar["Position"] switch
        {
            "TopLeft"     => Defaults.Classes.Position.TopLeft,
            "TopRight"    => Defaults.Classes.Position.TopRight,
            "BottomLeft"  => Defaults.Classes.Position.BottomLeft,
            "BottomCenter"=> Defaults.Classes.Position.BottomCenter,
            "BottomRight" => Defaults.Classes.Position.BottomRight,
            _             => Defaults.Classes.Position.TopCenter
        };
        config.SnackbarConfiguration.PreventDuplicates  = snackbar.GetValue<bool>("PreventDuplicates",  false);
        config.SnackbarConfiguration.NewestOnTop        = snackbar.GetValue<bool>("NewestOnTop",        true);
        config.SnackbarConfiguration.ShowCloseIcon      = snackbar.GetValue<bool>("ShowCloseIcon",      true);
        config.SnackbarConfiguration.VisibleStateDuration = snackbar.GetValue<int>("VisibleStateDuration", 4000);
    });

    builder.Services.AddApplicationServices();
    builder.Services.AddInfrastructureServices(builder.Configuration);
    builder.Services.AddScoped<INotificationService, NotificationService>();

    var app = builder.Build();

    using (var scope = app.Services.CreateScope())
    {
        var seeder = scope.ServiceProvider.GetRequiredService<SeedDataService>();
        await seeder.SeedAsync();
    }

    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Error");
        app.UseHsts();
    }

    app.UseHttpsRedirection();
    app.UseStaticFiles();
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseAntiforgery();
    app.UseSerilogRequestLogging();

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

            var safeReturn = !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith("/")
                ? returnUrl : "/dashboard";
            return Results.Redirect(safeReturn);
        }
        catch
        {
            return Results.Redirect("/login?error=1");
        }
    }).DisableAntiforgery();

    app.MapRazorComponents<MSG.BlazorApp.Web.Components.App>()
        .AddInteractiveServerRenderMode();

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
