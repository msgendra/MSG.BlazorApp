using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace MSG.BlazorApp.Application.Extensions;

public static class ApplicationServiceExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<ApplicationAssemblyMarker>();
        return services;
    }
}

public sealed class ApplicationAssemblyMarker { }
