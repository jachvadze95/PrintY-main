using BuildingBlocks.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using PrintY.SlicerWorker.Processes;
using PrintY.SlicerWorker.Slicing;

namespace PrintY.SlicerWorker;

public static class SlicerServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ISlicer"/> (PrusaSlicer), the process runner and file storage. The <c>Slicer</c> options
    /// are validated at start, so a missing executable or profile folder stops the worker before it takes work.
    /// </summary>
    public static IServiceCollection AddSlicer(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<SlicerOptions>()
            .Bind(configuration.GetSection(SlicerOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<SlicerOptions>, SlicerOptionsValidator>();

        services.TryAddSingleton(TimeProvider.System);
        services.AddFileStorage(configuration);
        services.TryAddSingleton<IProcessRunner, ProcessRunner>();
        services.TryAddSingleton<ProfileCatalog>();
        services.TryAddSingleton<JobFolders>();
        services.TryAddSingleton<ISlicer, PrusaSlicer>();
        services.AddHostedService<SlicerStartup>();
        return services;
    }
}
