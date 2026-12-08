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
/// keep the pipes open. Output that is not complete by then is reported as truncated.
/// </para>
/// </summary>
public sealed class ProcessRunner(TimeProvider timeProvider) : IProcessRunner
{
    /// <summary>Fixed locale, so tools format numbers the same way on every host.</summary>
    public const string Locale = "C.UTF-8";

    /// <summary>How long to wait for the end of stdout and stderr after the process has exited or was killed.</summary>
    public static readonly TimeSpan OutputGracePeriod = TimeSpan.FromSeconds(5);

    private const int ReadBufferChars = 4096;

    public async Task<ProcessOutcome> RunAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        Validate(spec);
        cancellationToken.ThrowIfCancellationRequested();

        using var process = new Process { StartInfo = CreateStartInfo(spec) };
        using var timeout = new CancellationTokenSource(spec.Timeout, timeProvider);
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        process.Start();
        process.StandardInput.Close();
        var stdout = new OutputCapture(process.StandardOutput, spec.MaxCapturedChars);
        var stderr = new OutputCapture(process.StandardError, spec.MaxCapturedChars);

        var killed = false;
        try
        {
            await process.WaitForExitAsync(stopping.Token);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            KillTree(process);
            await process.WaitForExitAsync(CancellationToken.None);
            killed = true;
        }

        var drained = await WaitForOutputAsync(stdout, stderr);
        if (killed)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        var (outText, outTruncated) = stdout.Snapshot();
        var (errText, errTruncated) = stderr.Snapshot();
        return new ProcessOutcome(process.ExitCode, killed, outText, errText, outTruncated || errTruncated || !drained);
    }

    private async Task<bool> WaitForOutputAsync(OutputCapture stdout, OutputCapture stderr)
    {
        try
        {
            await Task.WhenAll(stdout.Completion, stderr.Completion).WaitAsync(OutputGracePeriod, timeProvider);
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

    private static void KillTree(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Exited on its own between the cancellation and the kill.
        }
    }

    /// <summary>Reads a stream to its end, keeping the first characters. Safe to snapshot while it still reads.</summary>
    private sealed class OutputCapture
    {
        private readonly Lock _lock = new();
        private readonly StringBuilder _text = new();
        private readonly int _maxChars;
        private bool _truncated;

        public OutputCapture(StreamReader reader, int maxChars)
        {
            _maxChars = maxChars;
            Completion = DrainAsync(reader);
        }

        public Task Completion { get; }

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
            catch (ObjectDisposedException)
            {
                // Abandoned after the grace period: the runner returned and disposed the process.
            }
        }
    }
}
