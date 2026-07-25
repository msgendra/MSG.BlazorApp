using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Extensions;
using MSG.BlazorApp.Application.Features.Posts;
using MSG.BlazorApp.Contracts.Posts;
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
        services.Should().Contain(d => d.ServiceType == typeof(IValidator<CreatePostRequest>));
        services.Should().Contain(d => d.ServiceType == typeof(IValidator<UpdatePostRequest>));
    }

    [Fact]
    public void AddApplicationServices_DoesNotRegisterPostsValidators()
    {
        // Regression test for the Features:PostsEnabled=false startup-crash bug: the blanket
        // assembly-wide validator scan in ApplicationServiceExtensions must NOT pick up the
        // Posts validators, since they depend on IPostService, which is only registered when
        // the Posts feature flag is on. These two validators must come from AddPostsFeature
        // (see AddPostsFeature_RegistersAllPostsServices above), not from the blanket scan.
        var services = new ServiceCollection();

        services.AddApplicationServices();

        services.Should().NotContain(d => d.ServiceType == typeof(IValidator<CreatePostRequest>));
        services.Should().NotContain(d => d.ServiceType == typeof(IValidator<UpdatePostRequest>));
    }
}
