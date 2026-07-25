using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;

namespace MSG.BlazorApp.Infrastructure.Features.Posts;

public static class InfrastructurePostsFeatureExtensions
{
    public static IServiceCollection AddPostsFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PostTemplateSettings>(configuration.GetSection("Posts"));

        services.AddOutputCache();
        services.AddScoped<IPostService, PostService>();
        services.AddScoped<IPostMultimediaService, PostMultimediaService>();
        services.AddSingleton<IPostTemplateRenderer, PostTemplateRenderer>();
        services.AddScoped<IDocumentTextExtractor, DocumentTextExtractor>();

        return services;
    }
}
