using PrintY.SlicerWorker.Processes;

namespace PrintY.SlicerWorker.Slicing;

/// <summary>
/// At start: purges job folders left by a crash and loads the profile allow-list. It also takes the process runner, so
/// a refused containment (no child subreaper, unsupported OS) stops the worker here and never slices uncontained.
/// </summary>
public sealed class SlicerStartup(JobFolders jobFolders, ProfileCatalog profiles, IProcessRunner runner, ILogger<SlicerStartup> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(runner);
        var purged = jobFolders.PurgeStale();
        var profileNames = profiles.Names;
        SlicerLog.StaleJobFoldersPurged(logger, purged);
        SlicerLog.ProfilesLoaded(logger, profileNames);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
