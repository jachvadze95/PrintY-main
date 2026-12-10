using System.Runtime.InteropServices;

namespace PrintY.SlicerWorker.Processes.Native;

/// <summary>The only Linux native calls in the worker (libc). Blittable signatures, errno through <c>SetLastError</c>.</summary>
internal static partial class LinuxNative
{
    public const int PrSetChildSubreaper = 36;
    public const int SigKill = 9;
    public const int WNoHang = 1;
    public const int NoSuchProcess = 3;
    public const int NoChild = 10;

    /// <summary>Variadic in glibc; every argument is an integer, which is safe on x64 and arm64 Linux.</summary>
    [LibraryImport("libc", EntryPoint = "prctl", SetLastError = true)]
    public static partial int Prctl(int option, nuint arg2, nuint arg3, nuint arg4, nuint arg5);

    [LibraryImport("libc", EntryPoint = "kill", SetLastError = true)]
    public static partial int Kill(int pid, int signal);

    [LibraryImport("libc", EntryPoint = "waitpid", SetLastError = true)]
    public static partial int WaitPid(int pid, out int status, int options);
}
