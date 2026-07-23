using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Settings;

namespace MSG.BlazorApp.Infrastructure.Features.LinkedIn;

public static class InfrastructureLinkedInFeatureExtensions
{
    public static IServiceCollection AddLinkedInFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<LinkedInSettings>(configuration.GetSection("LinkedIn"));
        services.AddHttpClient("LinkedIn");

        services.AddScoped<ILinkedInApiClient, LinkedInApiClient>();
        services.AddScoped<ILinkedInConnectionService, LinkedInConnectionService>();
        services.AddScoped<ILinkedInCredentialService, LinkedInCredentialService>();
        services.AddScoped<ILinkedInPostService, LinkedInPostService>();
        services.AddTransient<LinkedInTokenRefreshJob>();

        return services;
    }
}
