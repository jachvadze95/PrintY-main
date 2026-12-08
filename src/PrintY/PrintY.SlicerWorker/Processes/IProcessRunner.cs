namespace PrintY.SlicerWorker.Processes;

/// <summary>Port for running an external tool to completion. Adapter: <see cref="ProcessRunner"/>.</summary>
public interface IProcessRunner
{
    /// <summary>
    /// Runs the process until it exits, the spec's timeout passes, or <paramref name="cancellationToken"/> is cancelled.
    /// On timeout or cancellation the whole process tree is killed. A timeout is reported in the outcome; caller
    /// cancellation throws <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ProcessOutcome> RunAsync(ProcessSpec spec, CancellationToken cancellationToken);
}

/// <summary>
/// What to run. Each entry of <paramref name="Arguments"/> reaches the process as exactly one argument; there is no
/// argument string and no shell.
/// </summary>
public sealed record ProcessSpec(
    string ExecutablePath,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory,
    TimeSpan Timeout,
    int MaxCapturedChars = ProcessSpec.DefaultMaxCapturedChars)
{
    public const int DefaultMaxCapturedChars = 64 * 1024;
}

/// <summary>Result of a run. Stdout and stderr hold at most the spec's MaxCapturedChars each.</summary>
public sealed record ProcessOutcome(int ExitCode, bool TimedOut, string Stdout, string Stderr, bool OutputTruncated);
