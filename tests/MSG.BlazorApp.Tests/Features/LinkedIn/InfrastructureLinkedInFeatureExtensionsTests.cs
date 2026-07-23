using System.Linq;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MSG.BlazorApp.Application.Features.LinkedIn;
using MSG.BlazorApp.Infrastructure.Features.LinkedIn;

namespace MSG.BlazorApp.Tests.Features.LinkedIn;

public class InfrastructureLinkedInFeatureExtensionsTests
{
    [Fact]
    public void AddLinkedInFeature_RegistersAllLinkedInServices()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LinkedIn:ClientId"] = "client-id",
                ["LinkedIn:ClientSecret"] = "client-secret",
                ["LinkedIn:RedirectUri"] = "https://localhost:5001/linkedin/callback",
                ["LinkedIn:ApiVersion"] = "202507"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddHttpClient();

        services.AddLinkedInFeature(configuration);

        services.Any(d => d.ServiceType == typeof(ILinkedInApiClient)).Should().BeTrue();
        services.Any(d => d.ServiceType == typeof(ILinkedInConnectionService)).Should().BeTrue();
        services.Any(d => d.ServiceType == typeof(ILinkedInPostService)).Should().BeTrue();
        services.Any(d => d.ServiceType == typeof(LinkedInTokenRefreshJob)).Should().BeTrue();
    }
}
