using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Domain.Entities;
using MSG.BlazorApp.Infrastructure.Authorization;
using MSG.BlazorApp.Infrastructure.Email;
using MSG.BlazorApp.Infrastructure.Persistence;
using MSG.BlazorApp.Infrastructure.Services;
using MSG.BlazorApp.Infrastructure.Settings;
using SendGrid;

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
        services.Configure<SmtpSettings>(configuration.GetSection("Smtp"));
        services.Configure<SendGridSettings>(configuration.GetSection("SendGrid"));

        // Template service (singleton — caches parsed templates across requests)
        services.AddSingleton<IEmailTemplateService, FluidEmailTemplateService>();

        // Provider — config-driven switch
        var emailProvider = configuration.GetValue<string>("Email:Provider") ?? "Smtp";
        if (emailProvider.Equals("SendGrid", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<ISendGridClient>(sp =>
                new SendGridClient(sp.GetRequiredService<IOptions<SendGridSettings>>().Value.ApiKey));
            services.AddScoped<IEmailProvider, SendGridEmailProvider>();
        }
        else
        {
            services.AddScoped<IEmailProvider, SmtpEmailProvider>();
        }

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
        services.AddScoped<IItemService, ItemService>();
        services.AddScoped<IItemMultimediaService, ItemMultimediaService>();
        services.AddScoped<ICountryService, CountryService>();
        services.AddScoped<IProvinceService, ProvinceService>();
        services.AddScoped<ICityService, CityService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IParameterService, ParameterService>();
        services.AddScoped<SeedDataService>();

        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        return services;
    }
}
