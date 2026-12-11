using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using PrintY.SlicerWorker.Processes.Native;

namespace PrintY.SlicerWorker.Processes;

/// <summary>
/// Linux (deployment and CI): this process is a child subreaper, so the kernel reparents every orphaned descendant of
/// a run to the worker (an orphan cannot escape that by changing its process group or session). After each run the sweep kills and reaps
/// the worker's direct children, round after round, because grandchildren reparent as their parents die. It signals
/// only unreaped children of this process (a PID cannot be reused before its parent reaps it) and reaps each with
/// <c>waitpid(pid)</c>, never <c>waitpid(-1)</c>, which would steal exit statuses from .NET's own process tracking.
/// Runs are serialised by <see cref="ProcessRunner"/>, so the sweep never meets another run's processes.
/// </summary>
internal sealed class LinuxSubreaperContainment : IProcessContainment
{
    private const int MaxRounds = 16;
    private static readonly TimeSpan _sweepLimit = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(10);

    public LinuxSubreaperContainment()
    {
        if (LinuxNative.Prctl(LinuxNative.PrSetChildSubreaper, 1, 0, 0, 0) != 0)
        {
            throw new InvalidOperationException($"The worker could not become a child subreaper (errno {Marshal.GetLastPInvokeError()}), so it cannot contain a slicer's children.");
        }
    }

    public IProcessScope Begin(Process started)
    {
        ArgumentNullException.ThrowIfNull(started);
        return new Scope(started.Id);
    }

    /// <summary>Direct children of <paramref name="parent"/>, from <c>/proc/&lt;pid&gt;/stat</c>. The name field may hold spaces and parentheses, so the fields are read after the last <c>)</c>.</summary>
    private static List<int> ChildrenOf(int parent)
    {
        List<int> children = [];
        foreach (var directory in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(directory), NumberStyles.None, CultureInfo.InvariantCulture, out var pid))
            {
                continue;
            }

            try
            {
                var stat = File.ReadAllText(Path.Join(directory, "stat"));
                var fields = stat[(stat.LastIndexOf(')') + 2)..].Split(' ');
                if (int.Parse(fields[1], CultureInfo.InvariantCulture) == parent)
                {
                    children.Add(pid);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentOutOfRangeException or IndexOutOfRangeException)
            {
                // Gone since the listing, or not readable: not ours to signal.
            }
        }

        return children;
    }

    private sealed class Scope(int runPid) : IProcessScope
    {
        public async Task<Exception?> KillRemainingAsync()
        {
            List<string> failures = [];
            try
            {
                var clock = Stopwatch.StartNew();
                for (var round = 0; round < MaxRounds && clock.Elapsed < _sweepLimit; round++)
                {
                    // The run's own process is .NET's to reap.
                    var children = ChildrenOf(Environment.ProcessId).Where(pid => pid != runPid).ToList();
                    if (children.Count == 0)
                    {
                        return failures.Count == 0 ? null : new InvalidOperationException(string.Join("; ", failures));
                    }

                    foreach (var pid in children)
                    {
                        if (LinuxNative.Kill(pid, LinuxNative.SigKill) != 0 && Marshal.GetLastPInvokeError() is var errno && errno != LinuxNative.NoSuchProcess)
                        {
                            failures.Add($"kill({pid}) failed, errno {errno}");
                        }
                    }

                    foreach (var pid in children)
                    {
                        await ReapAsync(pid, clock, failures);
                    }
                }

                failures.Add("children of the worker were still present after the sweep limit");
                return new InvalidOperationException(string.Join("; ", failures));
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        public void Dispose()
        {
        }

        private static async Task ReapAsync(int pid, Stopwatch clock, List<string> failures)
        {
            while (true)
            {
                var result = LinuxNative.WaitPid(pid, out _, LinuxNative.WNoHang);
                if (result == pid)
                {
                    return;
                }

                if (result < 0)
                {
                    var errno = Marshal.GetLastPInvokeError();
                    if (errno != LinuxNative.NoChild)
                    {
                        failures.Add($"waitpid({pid}) failed, errno {errno}");
                    }

                    return;
                }

                if (clock.Elapsed >= _sweepLimit)
                {
                    failures.Add($"process {pid} was not reaped in time");
                    return;
                }

                await Task.Delay(_pollInterval);
            }
        }
    }
}
