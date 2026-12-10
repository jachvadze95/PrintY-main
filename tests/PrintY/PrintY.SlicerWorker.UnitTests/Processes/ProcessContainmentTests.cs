using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PrintY.SlicerWorker.Processes;
using PrintY.SlicerWorker.UnitTests.TestSupport;

namespace PrintY.SlicerWorker.UnitTests.Processes;

/// <summary>
/// A run leaves nothing behind (#201). The first test uses the real containment of the OS the tests run on (Linux in CI,
/// Windows on a dev machine); the others use a recording fake, so the wiring is checked on every OS without native code.
/// </summary>
[Collection(RealProcesses.Name)]
public sealed class ProcessContainmentTests : IAsyncDisposable
{
    private const int TestTimeoutMs = 120_000;

    private readonly string _workingDirectory = Directory.CreateTempSubdirectory("printverse-containment-").FullName;
    private readonly FakeTimeProvider _time = new();
    private readonly RecordingContainment _containment = new();

    private TrackedProcess[] _started = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var process in _started)
        {
            TestProcess.Kill(process);
            Assert.True(await TestProcess.IsGoneAsync(process), $"process {process.Id} is still running");
        }

        await TestProcess.DeleteFolderAsync(_workingDirectory);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task A_grandchild_that_outlives_the_process_and_its_parent_is_killed_when_the_run_ends()
    {
        var runner = new ProcessRunner(_time, NullLogger<ProcessRunner>.Instance);

        // Where a grandchild inherits the runner's pipes (Windows), the bounded output wait ends the run, on fake time.
        var run = runner.RunAsync(TestProcess.Spec(_workingDirectory, ["orphan-chain"]), TestContext.Current.CancellationToken);
        _started = await TestProcess.WaitForPidsAsync(_workingDirectory);
        var outcome = await TestProcess.AdvanceUntilCompletedAsync(_time, run, ProcessRunner.OutputGracePeriod);

        Assert.Equal(0, outcome.ExitCode);
        Assert.Single(_started);
        Assert.True(await TestProcess.IsGoneAsync(_started[0]), "the grandchild is still running");
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Containment_is_begun_and_released_once_when_the_process_exits()
    {
        await NewRunner().RunAsync(TestProcess.Spec(_workingDirectory, ["exit", "0"]), TestContext.Current.CancellationToken);

        _containment.AssertBeganAndReleasedOnce();
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Containment_is_begun_and_released_once_when_the_process_fails()
    {
        var outcome = await NewRunner().RunAsync(TestProcess.Spec(_workingDirectory, ["exit", "3"]), TestContext.Current.CancellationToken);

        Assert.Equal(3, outcome.ExitCode);
        _containment.AssertBeganAndReleasedOnce();
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Containment_is_begun_and_released_once_on_timeout()
    {
        var spec = TestProcess.Spec(_workingDirectory, ["spawn-and-sleep"]);
        var run = NewRunner().RunAsync(spec, TestContext.Current.CancellationToken);
        _started = await TestProcess.WaitForPidsAsync(_workingDirectory);

        _time.Advance(spec.Timeout);
        var outcome = await run.WaitAsync(TestProcess.WaitLimit, TestContext.Current.CancellationToken);

        Assert.True(outcome.TimedOut);
        _containment.AssertBeganAndReleasedOnce();
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Containment_is_begun_and_released_once_on_cancellation()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = NewRunner().RunAsync(TestProcess.Spec(_workingDirectory, ["spawn-and-sleep"]), cancellation.Token);
        _started = await TestProcess.WaitForPidsAsync(_workingDirectory);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        _containment.AssertBeganAndReleasedOnce();
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Containment_is_released_once_when_an_exception_is_thrown_inside_the_run()
    {
        // The second timer is the bounded wait for the output. The process still holds the pipes (its child), so the
        // wait is not already complete when it is created, and the exception comes after the scope began.
        var runner = new ProcessRunner(new ThrowingTimeProvider(_time), NullLogger<ProcessRunner>.Instance, _containment);

        var run = runner.RunAsync(TestProcess.Spec(_workingDirectory, ["spawn-and-exit", "1"]), TestContext.Current.CancellationToken);
        _started = await TestProcess.WaitForPidsAsync(_workingDirectory);
        await Assert.ThrowsAsync<InvalidOperationException>(() => run.WaitAsync(TestProcess.WaitLimit, TestContext.Current.CancellationToken));

        _containment.AssertBeganAndReleasedOnce();
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task A_run_is_refused_when_containment_cannot_begin()
    {
        _containment.FailBegin = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => NewRunner().RunAsync(TestProcess.Spec(_workingDirectory, ["sleep"]), TestContext.Current.CancellationToken));

        Assert.Equal(0, _containment.Released);
    }

    private ProcessRunner NewRunner() => new(_time, NullLogger<ProcessRunner>.Instance, _containment);

    private sealed class RecordingContainment : IProcessContainment
    {
        public int Began { get; private set; }

        public int Swept { get; private set; }

        public int Released { get; private set; }

        public bool FailBegin { get; set; }

        public IProcessScope Begin(System.Diagnostics.Process started)
        {
            if (FailBegin)
            {
                throw new InvalidOperationException("containment refused");
            }

            Began++;
            return new Scope(this);
        }

        public void AssertBeganAndReleasedOnce()
        {
            Assert.Equal(1, Began);
            Assert.Equal(1, Swept);
            Assert.Equal(1, Released);
        }

        private sealed class Scope(RecordingContainment owner) : IProcessScope
        {
            public Task<Exception?> KillRemainingAsync()
            {
                owner.Swept++;
                return Task.FromResult<Exception?>(null);
            }

            public void Dispose() => owner.Released++;
        }
    }

    private sealed class ThrowingTimeProvider(TimeProvider inner) : TimeProvider
    {
        private int _timers;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            ++_timers > 1 ? throw new InvalidOperationException("timer refused") : inner.CreateTimer(callback, state, dueTime, period);
    }
}
