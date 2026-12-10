using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Orders.Infrastructure;

public static class OrdersInfrastructureExtensions
{
    /// <summary>
    /// Registers the Orders module's options and adapters. Its DbContext is registered by OrdersModule through
    /// <c>AddModuleDbContext</c>, with its outbox and inbox.
    /// </summary>
    public static IServiceCollection AddOrdersInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return services;
    }
}
