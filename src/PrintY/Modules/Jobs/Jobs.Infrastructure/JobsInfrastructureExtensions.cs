using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Jobs.Infrastructure;

public static class JobsInfrastructureExtensions
{
    /// <summary>
    /// Registers the Jobs module's options and port adapters. Its DbContext is registered by
    /// <c>JobsModule</c> through <c>AddModuleDbContext</c>, with its outbox and inbox.
    /// </summary>
    public static IServiceCollection AddJobsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return services;
    }
}
