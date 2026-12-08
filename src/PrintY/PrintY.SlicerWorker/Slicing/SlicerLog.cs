namespace PrintY.SlicerWorker.Slicing;

/// <summary>Source-generated log messages of the slicer worker. The slicer's output is capped before it is logged.</summary>
internal static partial class SlicerLog
{
    [LoggerMessage(EventId = 2000, Level = LogLevel.Information, Message = "Slicer exited with {ExitCode}. Stdout: {Stdout} Stderr: {Stderr} (truncated: {OutputTruncated})")]
    public static partial void SlicerSucceeded(ILogger logger, int exitCode, string stdout, string stderr, bool outputTruncated);

    [LoggerMessage(EventId = 2001, Level = LogLevel.Warning, Message = "Slicer failed with {ExitCode} (timed out: {TimedOut}). Stdout: {Stdout} Stderr: {Stderr} (truncated: {OutputTruncated})")]
    public static partial void SlicerFailed(ILogger logger, int exitCode, bool timedOut, string stdout, string stderr, bool outputTruncated);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Warning, Message = "Could not delete job folder {JobFolder}")]
    public static partial void JobFolderNotDeleted(ILogger logger, Exception exception, string jobFolder);

    [LoggerMessage(EventId = 2003, Level = LogLevel.Information, Message = "Purged {Count} stale job folders")]
    public static partial void StaleJobFoldersPurged(ILogger logger, int count);

    [LoggerMessage(EventId = 2004, Level = LogLevel.Information, Message = "Loaded slicer profiles {ProfileNames}")]
    public static partial void ProfilesLoaded(ILogger logger, IEnumerable<string> profileNames);
}
