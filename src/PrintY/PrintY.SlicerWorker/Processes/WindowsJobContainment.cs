using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using PrintY.SlicerWorker.Processes.Native;

namespace PrintY.SlicerWorker.Processes;

/// <summary>
/// Windows (development machines): one Job Object per run with <c>KILL_ON_JOB_CLOSE</c> and no breakaway, so a child
/// cannot leave it. The job is terminated after the run on every path and closed with the scope; closing the handle
/// also kills what is left if the worker crashes. Known gap: between <c>Process.Start</c> and the assignment the child
/// runs outside the job (.NET 10 cannot start a process suspended).
/// </summary>
internal sealed class WindowsJobContainment : IProcessContainment
{
    public IProcessScope Begin(Process started)
    {
        ArgumentNullException.ThrowIfNull(started);
        var job = WindowsNative.CreateJobObject(0, 0);
        if (job.IsInvalid)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "The job object for the run could not be created.");
        }

        try
        {
            var limit = new WindowsNative.JobObjectExtendedLimit();
            limit.BasicLimitInformation.LimitFlags = WindowsNative.JobObjectLimitKillOnJobClose;
            if (!WindowsNative.SetInformationJobObject(job, WindowsNative.JobObjectExtendedLimitInformation, ref limit, (uint)Marshal.SizeOf<WindowsNative.JobObjectExtendedLimit>()))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "The job object limits could not be set.");
            }

            if (!WindowsNative.AssignProcessToJobObject(job, started.SafeHandle))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "The process could not be assigned to the job object.");
            }
        }
        catch
        {
            job.Dispose();
            throw;
        }

        return new Scope(job);
    }

    private sealed class Scope(SafeJobHandle job) : IProcessScope
    {
        public Task<Exception?> KillRemainingAsync()
        {
            try
            {
                return Task.FromResult<Exception?>(WindowsNative.TerminateJobObject(job, 1)
                    ? null
                    : new Win32Exception(Marshal.GetLastPInvokeError(), "The job object could not be terminated."));
            }
            catch (Exception ex)
            {
                return Task.FromResult<Exception?>(ex);
            }
        }

        public void Dispose() => job.Dispose();
    }
}
