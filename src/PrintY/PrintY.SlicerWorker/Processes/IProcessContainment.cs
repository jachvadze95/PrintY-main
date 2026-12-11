using System.Diagnostics;

namespace PrintY.SlicerWorker.Processes;

/// <summary>
/// Guarantees that nothing a slicer run started outlives the run (#201). The port keeps native calls out of
/// <see cref="ProcessRunner"/>; the adapters are <see cref="LinuxSubreaperContainment"/> and <see cref="WindowsJobContainment"/>.
/// </summary>
internal interface IProcessContainment
{
    /// <summary>Puts a just-started process under containment. Throws when it cannot, and the run is then refused.</summary>
    IProcessScope Begin(Process started);
}

/// <summary>The containment of one run. Disposed exactly once, after <see cref="KillRemainingAsync"/>.</summary>
internal interface IProcessScope : IDisposable
{
    /// <summary>Kills everything the run left behind and waits a bounded time. Returns the failure, or null; never throws, because it runs from a <c>finally</c>.</summary>
    Task<Exception?> KillRemainingAsync();
}

internal static class ProcessContainment
{
    /// <summary>Linux and Windows are supported. Any other OS fails here (at startup), never "no containment".</summary>
    public static IProcessContainment ForCurrentOs() =>
        OperatingSystem.IsLinux() ? new LinuxSubreaperContainment()
        : OperatingSystem.IsWindows() ? new WindowsJobContainment()
        : throw new PlatformNotSupportedException("The slicer worker needs Linux or Windows: no other OS can contain a slicer's child processes.");
}
