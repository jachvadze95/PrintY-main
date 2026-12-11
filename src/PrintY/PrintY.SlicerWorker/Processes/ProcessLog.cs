namespace PrintY.SlicerWorker.Processes;

/// <summary>Source-generated log messages of the process runner.</summary>
internal static partial class ProcessLog
{
    [LoggerMessage(EventId = 1900, Level = LogLevel.Warning, Message = "Process {ProcessId} or part of its process tree could not be stopped and may still be running")]
    public static partial void TreeNotStopped(ILogger logger, Exception exception, int processId);

    [LoggerMessage(EventId = 1901, Level = LogLevel.Warning, Message = "Containment of process {ProcessId} could not remove everything the run left behind; it may still be running")]
    public static partial void ContainmentFailed(ILogger logger, Exception exception, int processId);
}
