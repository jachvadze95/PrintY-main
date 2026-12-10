using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Infrastructure;

public static class MaterialsInfrastructureExtensions
{
    /// <summary>
    /// Registers the Materials module's options and port adapters. Its DbContext is registered by
    /// <c>MaterialsModule</c> through <c>AddModuleDbContext</c>, with its outbox and inbox.
    /// </summary>
    public static IServiceCollection AddMaterialsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return services;
    }
}
