using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PrintY.SlicerWorker.Processes;
using PrintY.SlicerWorker.UnitTests.TestSupport;

namespace PrintY.SlicerWorker.UnitTests.Processes;

/// <summary>The real runner against PrintY.SlicerWorker.TestProcess. No slicer, no network.</summary>
[Collection(RealProcesses.Name)]
public sealed class ProcessRunnerTests : IAsyncDisposable
{
    private const int TestTimeoutMs = 120_000;
    private const string SecretVariable = "PRINTVERSE_RUNNER_TEST_SECRET";
    private const int MiB = 1024 * 1024;

    private readonly string _workingDirectory = Directory.CreateTempSubdirectory("printverse-runner-").FullName;
    private readonly FakeTimeProvider _time = new();
    private readonly ProcessRunner _runner;

    private TrackedProcess[] _started = [];

    public ProcessRunnerTests() => _runner = new ProcessRunner(_time, NullLogger<ProcessRunner>.Instance);

    public async ValueTask DisposeAsync()
    {
        Environment.SetEnvironmentVariable(SecretVariable, null);

        // Processes a test started: some are left running on purpose, others only if the runner regressed. Either way
        // they must not leak onto the machine, and they must be gone before the working folder can be deleted.
        // Each is identified by PID and start time, so a PID the OS has reused is never killed.
        foreach (var process in _started)
        {
            TestProcess.Kill(process);
            Assert.True(await TestProcess.IsGoneAsync(process), $"process {process.Id} is still running");
        }

        await TestProcess.DeleteFolderAsync(_workingDirectory);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task A_child_that_keeps_the_pipes_open_after_the_process_exits_does_not_hang_the_run()
    {
        // The parent writes more than any pipe buffer before it exits, so its write ends only after the runner has read
        // all but at most one buffer: whatever the timing, well over 1 MiB has arrived when the bounded wait gives up.
        // The cap is above the write, so OutputTruncated can only come from the wait giving up.
        var spec = TestProcess.Spec(_workingDirectory, ["spawn-and-exit", $"{2 * MiB}"], maxCapturedChars: 4 * MiB) with { Timeout = TimeSpan.FromDays(1) };
        var run = _runner.RunAsync(spec, TestContext.Current.CancellationToken);
        _started = await TestProcess.WaitForPidsAsync(_workingDirectory);

        var outcome = await TestProcess.AdvanceUntilCompletedAsync(_time, run, ProcessRunner.OutputGracePeriod);

        Assert.Equal(0, outcome.ExitCode);
        Assert.False(outcome.TimedOut);
        Assert.InRange(outcome.Stdout.Length, MiB, 2 * MiB);
        Assert.Equal(new string('x', outcome.Stdout.Length), outcome.Stdout);
        Assert.True(outcome.OutputTruncated);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Each_hostile_argument_arrives_unchanged_as_one_argument()
    {
        string[] hostile =
        [
            "a b", "\"quoted\"", "'single'", "a;b", "a && b", "a | b", "$(id)", "`id`", "--load", "-",
            "line1\nline2", "../../etc/passwd", "/etc/passwd", "C:\\Windows\\", "trailing\\", "\\\"", "%PATH%", "*",
            "modèle ✓ 模型", string.Empty,
        ];

        var outcome = await _runner.RunAsync(TestProcess.Spec(_workingDirectory, ["echo", .. hostile]), TestContext.Current.CancellationToken);

        Assert.Equal(0, outcome.ExitCode);
        Assert.Equal(hostile, JsonSerializer.Deserialize<string[]>(outcome.Stdout));
    }

    [Fact]
    public async Task An_argument_with_a_nul_character_is_refused()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _runner.RunAsync(TestProcess.Spec(_workingDirectory, ["echo", "a\0b"]), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_relative_executable_path_is_refused()
    {
        var spec = TestProcess.Spec(_workingDirectory, ["exit", "0"]) with { ExecutablePath = "dotnet" };

        await Assert.ThrowsAsync<ArgumentException>(() => _runner.RunAsync(spec, TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task The_environment_is_not_inherited()
    {
        Environment.SetEnvironmentVariable(SecretVariable, "must-not-leak");

        var outcome = await _runner.RunAsync(TestProcess.Spec(_workingDirectory, ["env"]), TestContext.Current.CancellationToken);

        var environment = JsonSerializer.Deserialize<Dictionary<string, string>>(outcome.Stdout)!;
        Assert.Equal(["HOME", "LANG", "PATH"], environment.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(_workingDirectory, environment["HOME"]);
        Assert.Equal(ProcessRunner.Locale, environment["LANG"]);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task The_exit_code_is_reported()
    {
        var outcome = await _runner.RunAsync(TestProcess.Spec(_workingDirectory, ["exit", "3"]), TestContext.Current.CancellationToken);

        Assert.Equal(3, outcome.ExitCode);
        Assert.False(outcome.TimedOut);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task A_flood_of_output_is_capped_and_does_not_block_the_process()
    {
        var outcome = await _runner.RunAsync(TestProcess.Spec(_workingDirectory, ["flood"], maxCapturedChars: 1000), TestContext.Current.CancellationToken);

        Assert.Equal(0, outcome.ExitCode);
        Assert.Equal(1000, outcome.Stdout.Length);
        Assert.True(outcome.OutputTruncated);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task A_timeout_kills_the_whole_process_tree()
    {
        var spec = TestProcess.Spec(_workingDirectory, ["spawn-and-sleep"]);
        var run = _runner.RunAsync(spec, TestContext.Current.CancellationToken);
        var pids = _started = await TestProcess.WaitForPidsAsync(_workingDirectory);
        Assert.Equal(2, pids.Length);
        Assert.All(pids, tracked => Assert.NotNull(tracked.StartTime));

        // Only the timeout runs on fake time. The bounded waits after the kill are never advanced, so they cannot expire
        // before the OS reports the kill; a real-time limit stops a run that a surviving child keeps open.
        _time.Advance(spec.Timeout);
        var outcome = await run.WaitAsync(TestProcess.WaitLimit, TestContext.Current.CancellationToken);

        Assert.True(outcome.TimedOut);
        Assert.True(await TestProcess.IsGoneAsync(pids[0]), "the process is still running");
        Assert.True(await TestProcess.IsGoneAsync(pids[1]), "its child is still running");
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Cancellation_kills_the_whole_process_tree_and_throws()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = _runner.RunAsync(TestProcess.Spec(_workingDirectory, ["spawn-and-sleep"]), cancellation.Token);
        var pids = _started = await TestProcess.WaitForPidsAsync(_workingDirectory);
        Assert.Equal(2, pids.Length);
        Assert.All(pids, tracked => Assert.NotNull(tracked.StartTime));

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        Assert.True(await TestProcess.IsGoneAsync(pids[0]), "the process is still running");
        Assert.True(await TestProcess.IsGoneAsync(pids[1]), "its child is still running");
    }
}
