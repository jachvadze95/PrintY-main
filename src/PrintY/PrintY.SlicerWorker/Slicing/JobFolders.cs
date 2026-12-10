using Microsoft.Extensions.Options;

namespace PrintY.SlicerWorker.Slicing;

/// <summary>
/// Per-job working folders under <see cref="SlicerOptions.WorkRoot"/>, named by a generated GUID (never anything
/// from the request). Only GUID-named folders are ever deleted, so a misconfigured work root loses nothing else.
/// </summary>
public sealed class JobFolders(IOptions<SlicerOptions> options, ILogger<JobFolders> logger)
{
    private const string FolderNameFormat = "N";

    public string Create()
    {
        var path = Path.Join(Path.GetFullPath(options.Value.WorkRoot), Guid.CreateVersion7().ToString(FolderNameFormat));
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>Deletes the folder and its contents. A failure is logged, not thrown, so it never fails a job.</summary>
    public void Delete(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SlicerLog.JobFolderNotDeleted(logger, ex, path);
        }
    }

    /// <summary>
    /// Deletes job folders left behind by a crash. Call before the worker takes work. A GUID-named entry that is a link
    /// (symlink, junction or any other reparse point) was not created by the worker, so it is left in place and logged, never followed.
    /// </summary>
    public int PurgeStale()
    {
        var purged = 0;
        foreach (var entry in new DirectoryInfo(options.Value.WorkRoot).EnumerateDirectories())
        {
            switch (Classify(entry.Name, IsLink(entry)))
            {
                case PurgeDecision.Delete:
                    Delete(entry.FullName);
                    purged++;
                    break;
                case PurgeDecision.SkipLink:
                    SlicerLog.JobFolderLinkSkipped(logger, entry.FullName);
                    break;
            }
        }

        return purged;
    }

    /// <summary>
    /// A link by <see cref="FileSystemInfo.LinkTarget"/> or by the <see cref="FileAttributes.ReparsePoint"/> attribute, which
    /// also covers reparse points that <c>LinkTarget</c> does not report, such as cloud placeholders.
    /// </summary>
    internal static bool IsLink(FileSystemInfo entry) =>
        entry.LinkTarget is not null || entry.Attributes.HasFlag(FileAttributes.ReparsePoint);

    /// <summary>What the purge does with a top-level entry of the work root: only a real GUID-named folder is deleted.</summary>
    internal static PurgeDecision Classify(string name, bool isLink) =>
        !Guid.TryParseExact(name, FolderNameFormat, out _) ? PurgeDecision.Keep
        : isLink ? PurgeDecision.SkipLink
        : PurgeDecision.Delete;
}

internal enum PurgeDecision
{
    /// <summary>Not a job folder name.</summary>
    Keep,

    /// <summary>A job folder name, but a link: left in place and logged.</summary>
    SkipLink,

    /// <summary>A job folder: deleted with its contents.</summary>
    Delete,
}
