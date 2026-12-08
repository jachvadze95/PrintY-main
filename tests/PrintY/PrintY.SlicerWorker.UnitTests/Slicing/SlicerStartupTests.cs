using Microsoft.Extensions.Logging.Abstractions;
using PrintY.SlicerWorker.Slicing;
using PrintY.SlicerWorker.UnitTests.TestSupport;

namespace PrintY.SlicerWorker.UnitTests.Slicing;

public sealed class SlicerStartupTests : IDisposable
{
    private readonly SlicerHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    [Fact]
    public async Task Start_purges_job_folders_left_by_a_crash()
    {
        var stale = _harness.JobFolders.Create();
        File.WriteAllText(Path.Join(stale, "input.stl"), "solid");
        var startup = new SlicerStartup(_harness.JobFolders, _harness.Profiles, NullLogger<SlicerStartup>.Instance);

        await startup.StartAsync(TestContext.Current.CancellationToken);

        Assert.Empty(_harness.JobFoldersLeft);
    }

    [Fact]
    public void Purging_keeps_folders_that_are_not_job_folders()
    {
        var other = Directory.CreateDirectory(Path.Join(_harness.Options.WorkRoot, "keep-me")).FullName;
        _harness.JobFolders.Create();

        var purged = _harness.JobFolders.PurgeStale();

        Assert.Equal(1, purged);
        Assert.Equal([other], _harness.JobFoldersLeft);
    }
}
