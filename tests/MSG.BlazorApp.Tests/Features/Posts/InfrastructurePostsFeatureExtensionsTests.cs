using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Infrastructure.Features.Posts;

namespace MSG.BlazorApp.Tests.Features.Posts;

public class InfrastructurePostsFeatureExtensionsTests
{
    [Fact]
    public void AddPostsFeature_RegistersAllPostsServices()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        services.AddPostsFeature(configuration);

        // Asserts against the ServiceCollection's registrations rather than resolving from a built
        // ServiceProvider, because PostService also needs IDbContextFactory<AppDbContext> and
        // ICurrentUserService — dependencies this isolated unit test deliberately doesn't wire up.
        // Matches the existing InfrastructureLinkedInFeatureExtensionsTests convention.
        services.Should().Contain(d => d.ServiceType == typeof(IPostService));
        services.Should().Contain(d => d.ServiceType == typeof(IPostMultimediaService));
        services.Should().Contain(d => d.ServiceType == typeof(IPostTemplateRenderer));
        services.Should().Contain(d => d.ServiceType == typeof(IDocumentTextExtractor));
    }
}
