namespace PrintY.SlicerWorker.Slicing;

/// <summary>At start: purges job folders left by a crash and loads the profile allow-list.</summary>
public sealed class SlicerStartup(JobFolders jobFolders, ProfileCatalog profiles, ILogger<SlicerStartup> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var purged = jobFolders.PurgeStale();
        var profileNames = profiles.Names;
        SlicerLog.StaleJobFoldersPurged(logger, purged);
        SlicerLog.ProfilesLoaded(logger, profileNames);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
