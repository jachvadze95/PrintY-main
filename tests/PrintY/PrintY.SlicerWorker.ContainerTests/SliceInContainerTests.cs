namespace PrintY.SlicerWorker.ContainerTests;

/// <summary>
/// The worker's real <c>PrusaSlicer</c> adapter and <c>ProcessRunner</c> against the real PrusaSlicer CLI, inside the
/// isolated Linux test image as a non-root user (#96). Each test runs one scenario of
/// <c>PrintY.SlicerWorker.ContainerProbe</c> in its own container; the scenario's own checks decide pass or fail, and
/// its output is attached to a failure.
/// </summary>
public sealed class SliceInContainerTests(SlicerContainerFixture container) : IClassFixture<SlicerContainerFixture>
{
    [Fact]
    public async Task Slicing_the_sample_cube_stores_non_empty_gcode_with_movement_commands()
    {
        var run = await container.RunScenarioAsync("slice");

        Assert.True(run is { ExitCode: 0 } && run.Stdout.Contains("PASS slice", StringComparison.Ordinal), run.ToString());
    }

    [Fact]
    public async Task An_output_path_that_is_a_symlink_is_refused()
    {
        var run = await container.RunScenarioAsync("symlink-output");

        Assert.True(run is { ExitCode: 0 } && run.Stdout.Contains("PASS symlink-output", StringComparison.Ordinal), run.ToString());
    }

    [Fact]
    public async Task Purging_stale_job_folders_leaves_a_symlinked_folder_and_its_target_alone()
    {
        var run = await container.RunScenarioAsync("purge-links");

        Assert.True(run is { ExitCode: 0 } && run.Stdout.Contains("PASS purge-links", StringComparison.Ordinal), run.ToString());
    }
}
