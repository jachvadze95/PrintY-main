using Catalog.Application.Models;
using Catalog.Infrastructure.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Catalog.Infrastructure;

public static class CatalogInfrastructureExtensions
{
    /// <summary>
    /// Registers the Catalog module's options and port adapters. Its DbContext is registered by CatalogModule through
    /// <c>AddModuleDbContext</c>, with its outbox and inbox. The adapters are plain type registrations, not factories,
    /// so Wolverine sees their DbContext and applies its transaction to the handlers that use them.
    /// </summary>
    public static IServiceCollection AddCatalogInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var uploads = configuration.GetSection(ModelFileUploadOptions.SectionName).Get<ModelFileUploadOptions>() ?? new ModelFileUploadOptions();
        if (uploads.MaxSizeBytes < 1)
        {
            throw new InvalidOperationException($"{ModelFileUploadOptions.SectionName}:MaxSizeBytes must be positive.");
        }

        services.AddSingleton(uploads);
        services.AddScoped<IModelRepository, ModelRepository>();
        services.AddScoped<IModelReader, ModelReader>();
        return services;
    }
}
