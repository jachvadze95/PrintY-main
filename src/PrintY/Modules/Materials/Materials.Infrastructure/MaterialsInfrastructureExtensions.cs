using Materials.Application.Filaments;
using Materials.Infrastructure.Filaments;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Infrastructure;

public static class MaterialsInfrastructureExtensions
{
    /// <summary>
    /// Registers the Materials module's options and port adapters. Its DbContext is registered by
    /// <c>MaterialsModule</c> through <c>AddModuleDbContext</c>, with its outbox and inbox. The adapters are plain type
    /// registrations, not factories, so Wolverine sees their DbContext and applies its transaction to the handlers that
    /// use them.
    /// </summary>
    public static IServiceCollection AddMaterialsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddScoped<IFilamentRepository, FilamentRepository>();
        services.AddScoped<IFilamentReader, FilamentReader>();
        return services;
    }
}
