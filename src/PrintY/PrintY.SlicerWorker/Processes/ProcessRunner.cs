using System.Diagnostics;
using System.Text;

namespace PrintY.SlicerWorker.Processes;

/// <summary>
/// Starts a process with <see cref="ProcessStartInfo.ArgumentList"/> only and <c>UseShellExecute = false</c>; the
/// argument-string APIs are banned by <c>build/BannedSymbols.txt</c> (docs/standards/security.md, "Processes").
/// The child gets a cleared environment with only <c>PATH</c>, <c>HOME</c> (its working directory, so no user
/// configuration is loaded) and <c>LANG</c>, so this process's settings and secrets never reach a tool that parses
/// untrusted files. Stdout and stderr are drained the whole time, so a full pipe cannot block the child, and only the
/// first <see cref="ProcessSpec.MaxCapturedChars"/> of each are kept.
/// <para>
/// A run never waits forever: the process is bounded by the spec's timeout, and once it has exited (or was killed)
/// the wait for the end of its output is bounded by <see cref="OutputGracePeriod"/>, because a child it started can
/// keep the pipes open. Output that is not complete by then is reported as truncated. The wait for the exit after a
/// kill is bounded the same way. On every path, including an unexpected exception, a process that has not exited is
/// killed with its tree. A child that outlives its parent is out of reach of the tree kill, so every run is also put under
/// an <see cref="IProcessContainment"/> (Linux: child subreaper and sweep; Windows: Job Object), released on every path (#201).
/// </para>
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    /// <summary>Fixed locale, so tools format numbers the same way on every host.</summary>
    public const string Locale = "C.UTF-8";

    /// <summary>How long to wait for the end of stdout and stderr after the process has exited or was killed.</summary>
    public static readonly TimeSpan OutputGracePeriod = TimeSpan.FromSeconds(5);

    private const int ReadBufferChars = 4096;

    /// <summary>
    /// One slicer run at a time per worker process, on every OS: the Linux sweep kills every child of the worker, so
    /// two concurrent runs would kill each other. A static is right here, because what it guards is the OS process.
    /// To slice in parallel, run more worker processes.
    /// </summary>
    private static readonly SemaphoreSlim _runLock = new(1, 1);

    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ProcessRunner> _logger;
    private readonly IProcessContainment _containment;

    /// <summary>Uses the containment of the current OS; on an unsupported OS this throws, so the worker fails at startup.</summary>
    public ProcessRunner(TimeProvider timeProvider, ILogger<ProcessRunner> logger)
        : this(timeProvider, logger, ProcessContainment.ForCurrentOs())
    {
    }

    internal ProcessRunner(TimeProvider timeProvider, ILogger<ProcessRunner> logger, IProcessContainment containment)
    {
        _timeProvider = timeProvider;
        _logger = logger;
        _containment = containment;
    }

    public async Task<ProcessOutcome> RunAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        Validate(spec);
        cancellationToken.ThrowIfCancellationRequested();

        await _runLock.WaitAsync(cancellationToken);
        try
        {
            return await RunLockedAsync(spec, cancellationToken);
        }
        finally
        {
            _runLock.Release();
        }
    }

    private async Task<ProcessOutcome> RunLockedAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        using var process = new Process { StartInfo = CreateStartInfo(spec) };

        // The timeout starts with the process, not while the run waits for the lock.
        using var timeout = new CancellationTokenSource(spec.Timeout, _timeProvider);
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        process.Start();
        IProcessScope? scope = null;
        OutputCapture? stdout = null;
        OutputCapture? stderr = null;
        var stopFailureLogged = false;
        try
        {
            scope = _containment.Begin(process);
            process.StandardInput.Close();
            stdout = new OutputCapture(process.StandardOutput, spec.MaxCapturedChars);
            stderr = new OutputCapture(process.StandardError, spec.MaxCapturedChars);

            var killed = false;
            try
            {
                await process.WaitForExitAsync(stopping.Token);
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                var stopFailure = await StopAsync(process);
                if (stopFailure is not null)
                {
                    // Logged before the cancellation check, so a caller's cancellation cannot hide it.
                    ProcessLog.TreeNotStopped(_logger, stopFailure, process.Id);
                    stopFailureLogged = true;
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (stopFailure is not null)
                {
                    throw new InvalidOperationException("The process timed out and its process tree could not be stopped.", stopFailure);
                }

                killed = true;
            }

            var drained = await WaitForOutputAsync(stdout, stderr);
            var (outText, outTruncated) = stdout.Snapshot();
            var (errText, errTruncated) = stderr.Snapshot();
            return new ProcessOutcome(process.ExitCode, killed, outText, errText, outTruncated || errTruncated || !drained);
        }
        finally
        {
            // Whatever ended the run (including an unexpected exception), nothing it started is left running or unobserved.
            // The kill is tried again after a failed stop, but that stop is logged once.
            stdout?.Abandon();
            stderr?.Abandon();
            if (!HasExited(process) && TryKillTree(process) is { } killFailure && !stopFailureLogged)
            {
                ProcessLog.TreeNotStopped(_logger, killFailure, process.Id);
            }

            // After the bounded output wait, so a lingering child's effect on the output is unchanged. Never throws.
            if (scope is not null)
            {
                if (await scope.KillRemainingAsync() is { } sweepFailure)
                {
                    ProcessLog.ContainmentFailed(_logger, sweepFailure, process.Id);
                }

                scope.Dispose();
            }
        }
    }

    /// <summary>Kills the tree and waits a bounded time for the exit. Returns why the process may still be running, or null.</summary>
    private async Task<Exception?> StopAsync(Process process)
    {
        var killFailure = TryKillTree(process);
        try
        {
            await process.WaitForExitAsync(CancellationToken.None).WaitAsync(OutputGracePeriod, _timeProvider);
            return killFailure;
        }
        catch (TimeoutException ex)
        {
            return killFailure ?? ex;
        }
    }

    private async Task<bool> WaitForOutputAsync(OutputCapture stdout, OutputCapture stderr)
    {
        try
        {
            await Task.WhenAll(stdout.Completion, stderr.Completion).WaitAsync(OutputGracePeriod, _timeProvider);
            return true;
        }
        catch (TimeoutException)
        {
            // A child still holds the pipes. Its reads end when it exits; the outcome keeps what arrived so far.
            return false;
        }
    }

    private static void Validate(ProcessSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (!Path.IsPathFullyQualified(spec.ExecutablePath) || !Path.IsPathFullyQualified(spec.WorkingDirectory))
        {
            throw new ArgumentException("The executable path and the working directory must be absolute.", nameof(spec));
        }

        // The OS cuts an argument at NUL, so it would silently become a different argument.
        if (spec.Arguments.Any(argument => argument is null || argument.Contains('\0', StringComparison.Ordinal)))
        {
            throw new ArgumentException("An argument is null or contains a NUL character.", nameof(spec));
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(spec.Timeout, TimeSpan.Zero, nameof(spec));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(spec.MaxCapturedChars, nameof(spec));
    }

    private static ProcessStartInfo CreateStartInfo(ProcessSpec spec)
    {
        var startInfo = new ProcessStartInfo(spec.ExecutablePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = spec.WorkingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        foreach (var argument in spec.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var path = Environment.GetEnvironmentVariable("PATH");
        startInfo.Environment.Clear();
        if (path is not null)
        {
            startInfo.Environment["PATH"] = path;
        }

        startInfo.Environment["HOME"] = spec.WorkingDirectory;
        startInfo.Environment["LANG"] = Locale;
        return startInfo;
    }

    /// <summary>
    /// Kills the whole tree. Never throws, by construction: it also runs from a <c>finally</c>, where a throw would
    /// replace the exception already in flight. A failure is returned so the caller decides what it means.
    /// </summary>
    private static Exception? TryKillTree(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            return null;
        }
        catch (InvalidOperationException)
        {
            // Exited on its own between the check and the kill.
            return null;
        }
        catch (Exception ex)
        {
            // Access denied, part of the tree could not be killed, or anything else: reported, never thrown.
            return ex;
        }
    }

    /// <summary>Never throws (it runs from a <c>finally</c>). When the state cannot be read, it answers "not exited", so a kill is tried.</summary>
    private static bool HasExited(Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch (InvalidOperationException)
        {
            // No process is associated any more.
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Reads a stream to its end, keeping the first characters. Safe to snapshot while it still reads.</summary>
    private sealed class OutputCapture
    {
        private readonly Lock _lock = new();
        private readonly StringBuilder _text = new();
        private readonly int _maxChars;
        private bool _truncated;
        private volatile bool _abandoned;

        public OutputCapture(StreamReader reader, int maxChars)
        {
            _maxChars = maxChars;
            Completion = DrainAsync(reader);
        }

        public Task Completion { get; }

        /// <summary>
        /// The runner no longer waits for this stream. A read that then fails (the process is disposed under it, which
        /// surfaces as <see cref="ObjectDisposedException"/> or <see cref="IOException"/> depending on the platform) ends
        /// the drain quietly, and an earlier fault is observed, so nothing fails unobserved.
        /// </summary>
        public void Abandon()
        {
            if (Completion.IsCompleted)
            {
                _ = Completion.Exception;
                return;
            }

            _abandoned = true;
            _ = Completion.ContinueWith(
                task => _ = task.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        public (string Text, bool Truncated) Snapshot()
        {
            lock (_lock)
            {
                return (_text.ToString(), _truncated);
            }
        }

        private async Task DrainAsync(StreamReader reader)
        {
            var buffer = new char[ReadBufferChars];
            try
            {
                int read;
                while ((read = await reader.ReadAsync(buffer.AsMemory(), CancellationToken.None)) > 0)
                {
                    lock (_lock)
                    {
                        var keep = Math.Min(read, _maxChars - _text.Length);
                        _text.Append(buffer, 0, keep);
                        _truncated |= keep < read;
                    }
                }
            }
            catch (Exception) when (_abandoned)
            {
                // Abandoned: the runner returned and disposed the process.
            }
        }
    }
}
