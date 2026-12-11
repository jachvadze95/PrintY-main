using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Time.Testing;
using PrintY.SlicerWorker.Processes;

namespace PrintY.SlicerWorker.UnitTests.TestSupport;

/// <summary>Starts PrintY.SlicerWorker.TestProcess through the dotnet host that runs these tests.</summary>
public static class TestProcess
{
    private static readonly TimeSpan _waitLimit = TimeSpan.FromSeconds(30);

    /// <summary>The <c>dotnet</c> host three folders above the shared runtime (<c>shared/Microsoft.NETCore.App/{version}</c>).</summary>
    public static string DotnetPath { get; } = Path.Join(
        Path.GetFullPath(Path.Join(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..")),
        OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");

    public static string AssemblyPath { get; } = Path.Join(AppContext.BaseDirectory, "PrintY.SlicerWorker.TestProcess.dll");

    /// <summary>Real-time bound for waits that fake time does not drive.</summary>
    public static TimeSpan WaitLimit => _waitLimit;

    public static ProcessSpec Spec(string workingDirectory, IReadOnlyList<string> arguments, int maxCapturedChars = ProcessSpec.DefaultMaxCapturedChars) =>
        new(DotnetPath, [AssemblyPath, .. arguments], workingDirectory, TimeSpan.FromMinutes(1), maxCapturedChars);

    /// <summary>
    /// Waits for the PIDs written by the <c>spawn-and-*</c> modes and records each process's start time, so a later
    /// check or kill never touches an unrelated process that reused the PID. The helper writes only PIDs of processes
    /// that are still running by design when the file is read (never the <c>spawn-and-exit</c> parent), so a recorded
    /// start time always belongs to the process the helper started. A start time that cannot be read fails the test
    /// here, so no test can leave a process it cannot identify, and therefore cannot kill or check, silently running.
    /// </summary>
    public static async Task<TrackedProcess[]> WaitForPidsAsync(string workingDirectory)
    {
        var path = Path.Join(workingDirectory, "pids.txt");
        using var limit = new CancellationTokenSource(_waitLimit);
        while (!File.Exists(path))
        {
            await Task.Delay(20, limit.Token);
        }

        var text = await File.ReadAllTextAsync(path, limit.Token);
        TrackedProcess[] tracked = [.. text.Split(' ').Select(pid => Track(int.Parse(pid, CultureInfo.InvariantCulture)))];
        if (tracked.FirstOrDefault(process => process.StartTime is null) is { } unreadable)
        {
            throw new InvalidOperationException($"The start time of process {unreadable.Id}, which runs by design, could not be read.");
        }

        return tracked;
    }

    /// <summary>
    /// Advances fake time by <paramref name="step"/> until <paramref name="run"/> completes, for a timer the runner
    /// creates at a moment the test cannot observe (the output grace period after a normal exit). Only for runs with no
    /// other fake-time wait that could expire early: each step expires any timer that exists at that moment.
    /// </summary>
    public static async Task<T> AdvanceUntilCompletedAsync<T>(FakeTimeProvider time, Task<T> run, TimeSpan step)
    {
        using var limit = new CancellationTokenSource(_waitLimit);
        while (!run.IsCompleted)
        {
            time.Advance(step);
            await Task.Delay(20, limit.Token);
        }

        return await run;
    }

    /// <summary>
    /// Deletes a test's working folder. On Windows a killed process releases its working directory a moment after it
    /// is reported gone, so the delete is retried briefly.
    /// </summary>
    public static async Task DeleteFolderAsync(string path)
    {
        var deadline = DateTime.UtcNow + _waitLimit;
        while (true)
        {
            try
            {
                Directory.Delete(path, recursive: true);
                return;
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                await Task.Delay(50);
            }
        }
    }

    /// <summary>Kills the tracked process if it still runs; a process that is gone, or a reused PID, is left alone.</summary>
    public static void Kill(TrackedProcess tracked)
    {
        ArgumentNullException.ThrowIfNull(tracked);
        try
        {
            using var process = Open(tracked);
            process?.Kill();
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
        }
    }

    /// <summary>True once the tracked process no longer runs; gives the OS a moment to tear a killed tree down.</summary>
    public static async Task<bool> IsGoneAsync(TrackedProcess tracked)
    {
        var deadline = DateTime.UtcNow + _waitLimit;
        while (IsRunning(tracked) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }

        return !IsRunning(tracked);
    }

    private static TrackedProcess Track(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return new TrackedProcess(pid, process.StartTime);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            // Gone or unreadable, which no listed process should be: WaitForPidsAsync fails on it.
            return new TrackedProcess(pid, null);
        }
    }

    private static bool IsRunning(TrackedProcess tracked)
    {
        try
        {
            using var process = Open(tracked);
            return process is not null && !process.HasExited && !IsZombie(tracked.Id);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    /// <summary>A zombie (exited, not yet reaped) still holds its PID, so it counts as not gone: the worker must reap what it kills.</summary>
    private static bool IsZombie(int pid)
    {
        if (!OperatingSystem.IsLinux())
        {
            return false;
        }

        try
        {
            var stat = File.ReadAllText($"/proc/{pid}/stat");
            return stat[(stat.LastIndexOf(')') + 2)..].StartsWith('Z');
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <summary>The live process behind <paramref name="tracked"/>, or null when it is gone or the PID now belongs to another process.</summary>
    private static Process? Open(TrackedProcess tracked)
    {
        if (tracked.StartTime is not { } startTime)
        {
            return null;
        }

        Process process;
        try
        {
            process = Process.GetProcessById(tracked.Id);
        }
        catch (ArgumentException)
        {
            return null;
        }

        try
        {
            if (process.StartTime == startTime)
            {
                return process;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
        }

        process.Dispose();
        return null;
    }
}

/// <summary>A process a test started, identified by PID and start time; <see cref="StartTime"/> is null if it could not be read.</summary>
public sealed record TrackedProcess(int Id, DateTime? StartTime);
