using BuildingBlocks.Application.Storage;
using PrintY.SlicerWorker.Processes;
using PrintY.SlicerWorker.Slicing;
using PrintY.SlicerWorker.UnitTests.TestSupport;

namespace PrintY.SlicerWorker.UnitTests.Slicing;

public sealed class PrusaSlicerTests : IDisposable
{
    private readonly SlicerHarness _harness = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _harness.Dispose();

    [Fact]
    public async Task Slicing_runs_the_slicer_with_the_fixed_argument_shape()
    {
        await _harness.StoreModelAsync(100);

        await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        var spec = _harness.Runner.LastCall;
        Assert.Equal(
            ["--export-gcode", "--load", _harness.ProfilePath, "--output", Path.Join(spec.WorkingDirectory, "output.gcode"), Path.Join(spec.WorkingDirectory, "input.stl")],
            spec.Arguments);
    }

    [Fact]
    public async Task Slicing_runs_the_configured_executable_in_a_generated_job_folder_under_the_work_root()
    {
        await _harness.StoreModelAsync(100);

        await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        var spec = _harness.Runner.LastCall;
        Assert.Equal(_harness.Options.ExecutablePath, spec.ExecutablePath);
        Assert.Equal(_harness.Options.WorkRoot, Path.GetDirectoryName(spec.WorkingDirectory));
        Assert.True(Guid.TryParseExact(Path.GetFileName(spec.WorkingDirectory), "N", out _));
        Assert.Equal(_harness.Options.Timeout, spec.Timeout);
    }

    [Fact]
    public async Task Slicing_copies_the_model_to_the_job_folder_and_stores_the_gcode()
    {
        await _harness.StoreModelAsync(100);

        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(new SliceResult(SlicerHarness.OutputKey, _harness.Runner.OutputToWrite!.Length), result.Value);
        Assert.Equal(new byte[100], _harness.Runner.InputSeen);
        Assert.Equal(_harness.Runner.OutputToWrite, await _harness.ReadStoredAsync(SlicerHarness.OutputKey));
    }

    [Fact]
    public async Task The_job_folder_is_deleted_after_success()
    {
        await _harness.StoreModelAsync(100);

        await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        Assert.Empty(_harness.JobFoldersLeft);
    }

    [Fact]
    public async Task The_job_folder_is_deleted_after_a_failure()
    {
        await _harness.StoreModelAsync(100);
        _harness.Runner.Outcome = new ProcessOutcome(1, false, string.Empty, "error", false);

        await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        Assert.Empty(_harness.JobFoldersLeft);
    }

    [Fact]
    public async Task The_job_folder_is_deleted_when_the_caller_cancels()
    {
        await _harness.StoreModelAsync(100);
        _harness.Runner.ThrowOnRun = new OperationCanceledException();

        await Assert.ThrowsAsync<OperationCanceledException>(() => _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct));

        Assert.Empty(_harness.JobFoldersLeft);
    }

    // Each of these is not a valid storage key, so it is rejected before anything touches the disk or the slicer.
    [Theory]
    [InlineData("models/a b.stl")]
    [InlineData("models/a\"b.stl")]
    [InlineData("models/a'b.stl")]
    [InlineData("models/a;rm -rf.stl")]
    [InlineData("models/a&&b.stl")]
    [InlineData("models/a|b.stl")]
    [InlineData("models/$(id).stl")]
    [InlineData("models/a\nb.stl")]
    [InlineData("../models/a.stl")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\models\\a.stl")]
    [InlineData("models/a\0.stl")]
    [InlineData("models/modèle.stl")]
    [InlineData("models/A.STL")]
    [InlineData("models/a.3mf")]
    [InlineData("models/a.obj")]
    [InlineData("")]
    public async Task A_hostile_input_key_is_rejected_and_the_slicer_never_runs(string inputKey)
    {
        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest with { InputKey = inputKey }, Ct);

        Assert.Equal("Slicer.InvalidRequest", result.Error.Code);
        Assert.Contains(nameof(SliceRequest.InputKey), result.Error.FieldErrors.Keys);
        Assert.Empty(_harness.Runner.Calls);
        Assert.Empty(_harness.JobFoldersLeft);
    }

    [Theory]
    [InlineData("gcode/a b.gcode")]
    [InlineData("gcode/a;b.gcode")]
    [InlineData("gcode/a&&b.gcode")]
    [InlineData("../gcode/a.gcode")]
    [InlineData("/etc/cron.d/a.gcode")]
    [InlineData("gcode/a\n.gcode")]
    public async Task A_hostile_output_key_is_rejected_and_the_slicer_never_runs(string outputKey)
    {
        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest with { OutputKey = outputKey }, Ct);

        Assert.Equal("Slicer.InvalidRequest", result.Error.Code);
        Assert.Contains(nameof(SliceRequest.OutputKey), result.Error.FieldErrors.Keys);
        Assert.Empty(_harness.Runner.Calls);
    }

    // Valid storage keys that look like options never reach the slicer: the input is always <job>/input.<ext>.
    [Theory]
    [InlineData("--load.stl")]
    [InlineData("models/--output.stl")]
    [InlineData("-/-.stl")]
    public async Task An_input_key_that_looks_like_an_option_never_appears_in_the_arguments(string inputKey)
    {
        await _harness.StoreModelAsync(100, inputKey);

        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest with { InputKey = inputKey }, Ct);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(_harness.Runner.LastCall.Arguments, argument => argument.Contains(inputKey, StringComparison.Ordinal));
        Assert.Equal(6, _harness.Runner.LastCall.Arguments.Count);
    }

    [Theory]
    [InlineData("models/a.gcode")]
    [InlineData("models/a.exe")]
    [InlineData("models/a")]
    public async Task An_input_that_is_not_a_model_file_is_rejected(string inputKey)
    {
        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest with { InputKey = inputKey }, Ct);

        Assert.Equal("Slicer.InvalidRequest", result.Error.Code);
        Assert.Empty(_harness.Runner.Calls);
    }

    [Fact]
    public async Task An_output_that_is_not_gcode_is_rejected()
    {
        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest with { OutputKey = "gcode/a.stl" }, Ct);

        Assert.Equal("Slicer.InvalidRequest", result.Error.Code);
        Assert.Empty(_harness.Runner.Calls);
    }

    [Theory]
    [InlineData("pla 0.2")]
    [InlineData("pla\"")]
    [InlineData("pla'")]
    [InlineData("pla;rm")]
    [InlineData("pla&&id")]
    [InlineData("pla|id")]
    [InlineData("$(id)")]
    [InlineData("--load")]
    [InlineData("-pla")]
    [InlineData("pla\n")]
    [InlineData("pla_0-2mm\n")]
    [InlineData("../pla_0-2mm")]
    [InlineData("profiles/pla_0-2mm")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\pla")]
    [InlineData("pla\0")]
    [InlineData("plä")]
    [InlineData("pla_0-2mm.ini")]
    [InlineData("..")]
    [InlineData("")]
    public async Task A_hostile_profile_name_is_rejected_and_the_slicer_never_runs(string profileName)
    {
        await _harness.StoreModelAsync(100);

        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest with { ProfileName = profileName }, Ct);

        Assert.Equal("Slicer.InvalidRequest", result.Error.Code);
        Assert.Contains(nameof(SliceRequest.ProfileName), result.Error.FieldErrors.Keys);
        Assert.Empty(_harness.Runner.Calls);
    }

    [Theory]
    [InlineData("petg")]
    [InlineData("PLA_0-2MM")]
    public async Task A_profile_that_is_not_on_the_allow_list_is_rejected(string profileName)
    {
        await _harness.StoreModelAsync(100);

        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest with { ProfileName = profileName }, Ct);

        Assert.Equal(SlicerErrors.UnknownProfile(profileName), result.Error);
        Assert.Empty(_harness.Runner.Calls);
    }

    [Fact]
    public async Task A_missing_input_fails_with_not_found()
    {
        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        Assert.Equal(FileStorageErrors.NotFound(SlicerHarness.InputKey), result.Error);
        Assert.Empty(_harness.Runner.Calls);
        Assert.Empty(_harness.JobFoldersLeft);
    }

    [Fact]
    public async Task An_input_at_the_size_limit_is_sliced()
    {
        await _harness.StoreModelAsync(SlicerHarness.MaxInputBytes);

        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task An_input_over_the_size_limit_is_rejected_before_the_slicer_runs()
    {
        await _harness.StoreModelAsync(SlicerHarness.MaxInputBytes + 1);

        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        Assert.Equal(SlicerErrors.InputTooLarge(SlicerHarness.MaxInputBytes), result.Error);
        Assert.Empty(_harness.Runner.Calls);
        Assert.Empty(_harness.JobFoldersLeft);
    }

    [Fact]
    public async Task An_output_over_the_size_limit_fails_and_is_not_stored()
    {
        await _harness.StoreModelAsync(100);
        _harness.Runner.OutputToWrite = new byte[SlicerHarness.MaxOutputBytes + 1];

        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        Assert.Equal(SlicerErrors.OutputTooLarge(SlicerHarness.MaxOutputBytes), result.Error);
        Assert.Null(await _harness.ReadStoredAsync(SlicerHarness.OutputKey));
        Assert.Empty(_harness.JobFoldersLeft);
    }

    // A process left running after the slicer exited keeps writing: the store reads only the checked length.
    [Fact]
    public async Task Output_that_grows_after_the_size_check_is_stored_only_up_to_the_checked_length()
    {
        await _harness.StoreModelAsync(100);
        var written = _harness.Runner.OutputToWrite!;
        _harness.HookedStorage.BeforeSave = () => File.AppendAllBytes(
            Path.Join(_harness.Runner.LastCall.WorkingDirectory, PrusaSlicer.OutputFileName),
            new byte[SlicerHarness.MaxOutputBytes]);

        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(written.Length, result.Value.OutputBytes);
        Assert.Equal(written, await _harness.ReadStoredAsync(SlicerHarness.OutputKey));
        Assert.Empty(_harness.JobFoldersLeft);
    }

    [Fact]
    public async Task A_non_zero_exit_fails_and_stores_nothing()
    {
        await _harness.StoreModelAsync(100);
        _harness.Runner.Outcome = new ProcessOutcome(3, false, string.Empty, "bad model", false);

        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        Assert.Equal(SlicerErrors.SlicerFailed(3), result.Error);
        Assert.Null(await _harness.ReadStoredAsync(SlicerHarness.OutputKey));
    }

    [Fact]
    public async Task A_timeout_fails_and_stores_nothing()
    {
        await _harness.StoreModelAsync(100);
        _harness.Runner.Outcome = new ProcessOutcome(-1, true, string.Empty, string.Empty, false);

        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        Assert.Equal(SlicerErrors.TimedOut(_harness.Options.Timeout), result.Error);
        Assert.Null(await _harness.ReadStoredAsync(SlicerHarness.OutputKey));
    }

    [Fact]
    public async Task A_zero_exit_without_output_fails_with_output_missing()
    {
        await _harness.StoreModelAsync(100);
        _harness.Runner.OutputToWrite = null;

        var result = await _harness.Slicer.SliceAsync(SlicerHarness.ValidRequest, Ct);

        Assert.Equal(SlicerErrors.OutputMissing(), result.Error);
    }
}
