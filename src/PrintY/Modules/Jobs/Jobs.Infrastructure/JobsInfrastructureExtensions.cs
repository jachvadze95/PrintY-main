using Jobs.Application.PrintJobs;
using Jobs.Infrastructure.PrintJobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Jobs.Infrastructure;

public static class JobsInfrastructureExtensions
{
    /// <summary>
    /// Registers the Jobs module's options and port adapters. Its DbContext is registered by
    /// <c>JobsModule</c> through <c>AddModuleDbContext</c>, with its outbox and inbox. The adapters are plain type
    /// registrations, not factories, so Wolverine sees their DbContext and applies its transaction to the handlers that
    /// use them.
    /// </summary>
    public static IServiceCollection AddJobsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddScoped<IPrintJobRepository, PrintJobRepository>();
        services.AddScoped<IPrintJobReader, PrintJobReader>();
        return services;
    }
}
