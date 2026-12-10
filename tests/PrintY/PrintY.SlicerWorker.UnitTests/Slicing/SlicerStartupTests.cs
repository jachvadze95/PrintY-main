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
        var startup = new SlicerStartup(_harness.JobFolders, _harness.Profiles, _harness.Runner, NullLogger<SlicerStartup>.Instance);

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

    [Theory]
    [InlineData("0193a1b2c3d47e8f9a0b1c2d3e4f5a6b", false, nameof(PurgeDecision.Delete))]
    [InlineData("0193a1b2c3d47e8f9a0b1c2d3e4f5a6b", true, nameof(PurgeDecision.SkipLink))]
    [InlineData("keep-me", false, nameof(PurgeDecision.Keep))]
    [InlineData("keep-me", true, nameof(PurgeDecision.Keep))]
    [InlineData("0193a1b2-c3d4-7e8f-9a0b-1c2d3e4f5a6b", false, nameof(PurgeDecision.Keep))]
    [InlineData("0193A1B2C3D47E8F9A0B1C2D3E4F5A6B.old", false, nameof(PurgeDecision.Keep))]
    [InlineData("", false, nameof(PurgeDecision.Keep))]
    public void Only_a_real_job_folder_is_deleted_and_a_link_is_never_followed(string name, bool isLink, string expected)
    {
        Assert.Equal(Enum.Parse<PurgeDecision>(expected), JobFolders.Classify(name, isLink));
    }
}
