using Mediator;
using Microsoft.Extensions.DependencyInjection;

namespace Chalkboard.Application;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddChalkboardApplication(this IServiceCollection services)
    {
        services.AddMediator((MediatorOptions options) =>
        {
            options.ServiceLifetime = ServiceLifetime.Transient;
        });

        return services;
    }
}
