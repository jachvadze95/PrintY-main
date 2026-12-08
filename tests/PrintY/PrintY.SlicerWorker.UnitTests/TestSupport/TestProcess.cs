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

    public static ProcessSpec Spec(string workingDirectory, IReadOnlyList<string> arguments, int maxCapturedChars = ProcessSpec.DefaultMaxCapturedChars) =>
        new(DotnetPath, [AssemblyPath, .. arguments], workingDirectory, TimeSpan.FromMinutes(1), maxCapturedChars);

    /// <summary>Waits for the PIDs written by the <c>spawn-and-sleep</c> mode.</summary>
    public static async Task<int[]> WaitForPidsAsync(string workingDirectory)
    {
        var path = Path.Join(workingDirectory, "pids.txt");
        using var limit = new CancellationTokenSource(_waitLimit);
        while (!File.Exists(path))
        {
            await Task.Delay(20, limit.Token);
        }

        var text = await File.ReadAllTextAsync(path, limit.Token);
        return [.. text.Split(' ').Select(pid => int.Parse(pid, CultureInfo.InvariantCulture))];
    }

    /// <summary>
    /// Advances fake time by <paramref name="step"/> until <paramref name="run"/> completes, for timers the runner
    /// creates at a moment the test cannot observe (such as the output grace period after the process exits).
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

    /// <summary>Kills a process the test left running on purpose; a process that is already gone is fine.</summary>
    public static void Kill(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            process.Kill();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
        }
    }

    /// <summary>True once no process with the PID is running; gives the OS a moment to tear a killed tree down.</summary>
    public static async Task<bool> IsGoneAsync(int pid)
    {
        var deadline = DateTime.UtcNow + _waitLimit;
        while (IsRunning(pid) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }

        return !IsRunning(pid);
    }

    private static bool IsRunning(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
