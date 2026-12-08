using BuildingBlocks.Application.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Infrastructure.Storage;

public static class FileStorageServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IFileStorage"/> with the adapter named by <c>FileStorage:Provider</c>
    /// (default <c>Local</c>). An unknown provider throws here, so the service fails at startup.
    /// </summary>
    public static IServiceCollection AddFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var options = configuration.GetSection(FileStorageOptions.SectionName).Get<FileStorageOptions>() ?? new FileStorageOptions();

        if (string.Equals(options.Provider, FileStorageProviders.Local, StringComparison.OrdinalIgnoreCase))
        {
            services.AddOptions<LocalFileStorageOptions>()
                .Bind(configuration.GetSection(LocalFileStorageOptions.SectionName))
                .ValidateDataAnnotations()
                .Validate(
                    o => LocalDiskFileStorage.IsValidRoot(o.RootPath),
                    $"{LocalFileStorageOptions.SectionName}:RootPath must be an absolute path and not a filesystem root.")
                .ValidateOnStart();
            services.AddSingleton<IFileStorage>(sp =>
                new LocalDiskFileStorage(sp.GetRequiredService<IOptions<LocalFileStorageOptions>>().Value.RootPath));
            return services;
        }

        throw new InvalidOperationException(
            $"Unknown {FileStorageOptions.SectionName}:Provider '{options.Provider}'. Known providers: {FileStorageProviders.Local}.");
    }
}
