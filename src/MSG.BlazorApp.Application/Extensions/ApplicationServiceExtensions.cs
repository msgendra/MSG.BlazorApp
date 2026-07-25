using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MSG.BlazorApp.Application.Features.Posts;

namespace MSG.BlazorApp.Application.Extensions;

public static class ApplicationServiceExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<ApplicationAssemblyMarker>(
            ServiceLifetime.Scoped,
            filter => filter.ValidatorType != typeof(CreatePostRequestValidator)
                && filter.ValidatorType != typeof(UpdatePostRequestValidator));
        return services;
    }
}

public sealed class ApplicationAssemblyMarker { }
