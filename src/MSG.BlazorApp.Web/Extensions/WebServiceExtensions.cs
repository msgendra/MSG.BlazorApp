using Microsoft.AspNetCore.Authorization;
using MudBlazor;
using MudBlazor.Services;
using MSG.BlazorApp.Web.Authorization;
using MSG.BlazorApp.Web.Configuration;
using MSG.BlazorApp.Web.Services;
using Serilog;

namespace MSG.BlazorApp.Web.Extensions;

public static class WebServiceExtensions
{
    public static WebApplicationBuilder AddWebServices(this WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((context, services, configuration) =>
            configuration.ReadFrom.Configuration(context.Configuration)
                         .ReadFrom.Services(services)
                         .Enrich.FromLogContext());

        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents();

        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddLocalization();

        var snackbar = builder.Configuration.GetSection("MudBlazor:Snackbar");
        builder.Services.AddMudServices(config =>
        {
            config.SnackbarConfiguration.PositionClass = snackbar["Position"] switch
            {
                "TopLeft"      => Defaults.Classes.Position.TopLeft,
                "TopRight"     => Defaults.Classes.Position.TopRight,
                "BottomLeft"   => Defaults.Classes.Position.BottomLeft,
                "BottomCenter" => Defaults.Classes.Position.BottomCenter,
                "BottomRight"  => Defaults.Classes.Position.BottomRight,
                _              => Defaults.Classes.Position.TopCenter
            };
            config.SnackbarConfiguration.PreventDuplicates    = snackbar.GetValue<bool>("PreventDuplicates",    false);
            config.SnackbarConfiguration.NewestOnTop          = snackbar.GetValue<bool>("NewestOnTop",          true);
            config.SnackbarConfiguration.ShowCloseIcon        = snackbar.GetValue<bool>("ShowCloseIcon",        true);
            config.SnackbarConfiguration.VisibleStateDuration = snackbar.GetValue<int>("VisibleStateDuration",  4000);
        });

        builder.Services.Configure<AppSettings>(builder.Configuration.GetSection(AppSettings.SectionName));

        builder.Services.AddScoped<INotificationService, NotificationService>();
        builder.Services.AddScoped<UserSessionState>();

        return builder;
    }
}
