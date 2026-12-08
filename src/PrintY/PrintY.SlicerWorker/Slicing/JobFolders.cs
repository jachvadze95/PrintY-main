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

    /// <summary>Deletes job folders left behind by a crash. Call before the worker takes work.</summary>
    public int PurgeStale()
    {
        var stale = Directory
            .EnumerateDirectories(options.Value.WorkRoot)
            .Where(folder => Guid.TryParseExact(Path.GetFileName(folder), FolderNameFormat, out _))
            .ToList();

        foreach (var folder in stale)
        {
            Delete(folder);
        }

        return stale.Count;
    }
}
