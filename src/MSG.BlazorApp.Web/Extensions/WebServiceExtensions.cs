using Microsoft.AspNetCore.DataProtection;
using MudBlazor;
using MudBlazor.Extensions;
using MudBlazor.Services;
using MSG.BlazorApp.Web.Configuration;
using MSG.BlazorApp.Web.Routing;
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
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddLocalization();

        builder.Services.AddDataProtection()
            .SetApplicationName("MSG.BlazorApp")
            .PersistKeysToFileSystem(new DirectoryInfo(
                Path.Combine(builder.Environment.ContentRootPath, "App_Data", "DataProtection-Keys")));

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
        builder.Services.AddMudExtensions();

        builder.Services.AddOutputCache(options =>
        {
            options.AddPolicy("PostsPublic", policy => policy
                .With(ctx => PublicPostsRoute.Matches(ctx.HttpContext.Request.Path)
                    || PublicItemsRoute.IsCacheable(ctx.HttpContext.Request.Path))
                // A single shared tag: OutputCachePolicyBuilder applies every .Tag(...) to every
                // response the .With(...) predicate admits -- there is no conditional tagging, so
                // per-feature tag isolation is not achievable with this policy shape. Over-eviction
                // (a Post write also clearing /items, and vice versa) is intentional and accepted:
                // it is only ever extra cache misses, and the 10-minute expiry below is already the
                // ceiling on staleness anyway.
                .Tag("public-content")
                .Expire(TimeSpan.FromMinutes(10))
                .VaryByValue(ctx => new KeyValuePair<string, string>(
                    "culture", ctx.Request.Cookies[".AspNetCore.Culture"] ?? "default")));
        });

        builder.Services.Configure<AppSettings>(builder.Configuration.GetSection(AppSettings.SectionName));

        builder.Services.AddScoped<INotificationService, NotificationService>();
        builder.Services.AddScoped<UserSessionState>();

        return builder;
    }
}
