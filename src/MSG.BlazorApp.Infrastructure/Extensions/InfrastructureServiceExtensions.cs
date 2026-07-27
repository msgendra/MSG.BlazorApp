using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Authorization;
using MSG.BlazorApp.Infrastructure.Email;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Features.Posts;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Security;
using MSG.BlazorApp.Infrastructure.Services;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Extensions;

public static class InfrastructureServiceExtensions
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContextFactory<AppDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.EnableRetryOnFailure();
            }), ServiceLifetime.Scoped);

        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
        {
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequiredLength = 8;
            options.Password.RequireNonAlphanumeric = false;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.User.RequireUniqueEmail = true;
        })
        .AddEntityFrameworkStores<AppDbContext>()
        .AddDefaultTokenProviders()
        .AddClaimsPrincipalFactory<ApplicationUserClaimsPrincipalFactory>();

        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/login";
            options.LogoutPath = "/logout";
            options.AccessDeniedPath = "/access-denied";
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;
            options.Cookie.HttpOnly = true;
            // SameAsRequest (not Always): the project's own launchSettings.json exposes a
            // plain-http endpoint even under the "https" profile -- forcing Always would
            // silently break auth there. Production is unaffected: UseHsts()/UseHttpsRedirection()
            // already force every request to HTTPS before this cookie is ever set.
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.Cookie.SameSite = SameSiteMode.Lax;
        });

        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseFilter(new AutomaticRetryAttribute
            {
                Attempts = 5,
                DelaysInSeconds = new[] { 60, 300, 900, 1800, 3600 }
            })
            .UsePostgreSqlStorage(c =>
                c.UseNpgsqlConnection(connectionString),
                new PostgreSqlStorageOptions
                {
                    SchemaName = "hangfire",
                    PrepareSchemaIfNecessary = true
                }));

        services.AddHangfireServer(options =>
        {
            options.Queues = configuration.GetSection("Hangfire:Queues").Get<string[]>()
                ?? new[] { "critical", "default", "low" };
            options.WorkerCount = configuration.GetValue("Hangfire:WorkerCount", Environment.ProcessorCount * 2);
        });

        services.AddHttpClient();
        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddSingleton<IRequestThrottle, MemoryCacheRequestThrottle>();
        services.AddHybridCache(options =>
        {
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromDays(30),
                LocalCacheExpiration = TimeSpan.FromDays(30)
            };
        });

        // Email settings
        services.Configure<EmailSettings>(configuration.GetSection("Email"));

        // Template service (singleton — caches parsed templates across requests)
        services.AddSingleton<IEmailTemplateService, FluidEmailTemplateService>();

        // Provider — routed dynamically per send: SendGrid if an API key is configured, else SMTP
        services.AddKeyedScoped<IEmailSender, SmtpEmailProvider>("Smtp");
        services.AddKeyedScoped<IEmailSender, SendGridEmailProvider>("SendGrid");
        services.AddScoped<IEmailProvider>(sp => new EmailProviderRouter(
            sp.GetRequiredService<IParameterService>(),
            sp.GetRequiredKeyedService<IEmailSender>("Smtp"),
            sp.GetRequiredKeyedService<IEmailSender>("SendGrid")));

        // Job service (scoped) + job class (transient — Hangfire resolves fresh per execution)
        services.AddScoped<IEmailJobService, EmailJobService>();
        services.AddTransient<EmailSendJob>();

        services.AddScoped<IBackgroundJobService, HangfireBackgroundJobService>();
        services.AddScoped<IImageService, ImageService>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ILogFileService, LogFileService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IItemCategoryService, ItemCategoryService>();
        services.AddScoped<ICurrencyService, CurrencyService>();
        services.AddScoped<ILanguageService, LanguageService>();
        services.AddScoped<IItemService, ItemService>();
        services.AddScoped<IItemMultimediaService, ItemMultimediaService>();
        services.Configure<ItemTemplateSettings>(configuration.GetSection("Items"));
        services.AddSingleton<IItemTemplateRenderer, ItemTemplateRenderer>();
        services.AddScoped<ICountryService, CountryService>();
        services.AddScoped<IProvinceService, ProvinceService>();
        services.AddScoped<ICityService, CityService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IParameterService, ParameterService>();
        services.AddScoped<SeedDataService>();

        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        if (configuration.GetValue<bool>("Features:LinkedInEnabled"))
        {
            services.AddLinkedInFeature(configuration);
        }

        if (configuration.GetValue<bool>("Features:PostsEnabled"))
        {
            services.AddPostsFeature(configuration);
        }

        return services;
    }
}
