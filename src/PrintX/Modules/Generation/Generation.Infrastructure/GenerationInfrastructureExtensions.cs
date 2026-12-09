using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Generation.Infrastructure;

public static class GenerationInfrastructureExtensions
{
    /// <summary>
    /// Registers the Generation module's options and adapters. Its DbContext is registered by GenerationModule through
    /// <c>AddModuleDbContext</c>, with its outbox and inbox.
    /// </summary>
    public static IServiceCollection AddGenerationInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return services;
    }
}
