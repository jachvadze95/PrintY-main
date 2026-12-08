using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;
using PrintY.SlicerWorker.Processes;

namespace PrintY.SlicerWorker.Slicing;

/// <summary>The <c>Slicer</c> configuration section, validated at start.</summary>
public sealed class SlicerOptions
{
    public const string SectionName = "Slicer";

    /// <summary>Absolute path of the PrusaSlicer console executable.</summary>
    [Required]
    public string ExecutablePath { get; set; } = string.Empty;

    /// <summary>Absolute folder whose top-level <c>*.ini</c> files are the allowed profiles.</summary>
    [Required]
    public string ProfileDirectory { get; set; } = string.Empty;

    /// <summary>Absolute folder for per-job working folders. Leftover job folders in it are deleted at start.</summary>
    [Required]
    public string WorkRoot { get; set; } = string.Empty;

    public TimeSpan Timeout { get; set; } = TimeSpan.FromMinutes(10);

    public long MaxInputBytes { get; set; } = 200L * 1024 * 1024;

    public long MaxOutputBytes { get; set; } = 1024L * 1024 * 1024;

    /// <summary>Characters of stdout and of stderr kept for the log.</summary>
    public int MaxCapturedChars { get; set; } = ProcessSpec.DefaultMaxCapturedChars;
}

/// <summary>Paths must be absolute and exist (the work root must not be a filesystem root); limits must be positive.</summary>
public sealed class SlicerOptionsValidator : IValidateOptions<SlicerOptions>
{
    public ValidateOptionsResult Validate(string? name, SlicerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();
        if (!IsAbsolute(options.ExecutablePath) || !File.Exists(options.ExecutablePath))
        {
            failures.Add("Slicer:ExecutablePath must be an absolute path to an existing file.");
        }

        if (!IsAbsolute(options.ProfileDirectory) || !Directory.Exists(options.ProfileDirectory))
        {
            failures.Add("Slicer:ProfileDirectory must be an absolute path to an existing folder.");
        }

        if (!IsAbsolute(options.WorkRoot) || !Directory.Exists(options.WorkRoot) || IsFilesystemRoot(options.WorkRoot))
        {
            failures.Add("Slicer:WorkRoot must be an absolute path to an existing folder that is not a filesystem root.");
        }

        if (options.Timeout <= TimeSpan.Zero || options.MaxInputBytes <= 0 || options.MaxOutputBytes <= 0 || options.MaxCapturedChars <= 0)
        {
            failures.Add("Slicer:Timeout, MaxInputBytes, MaxOutputBytes and MaxCapturedChars must be greater than zero.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static bool IsAbsolute(string? path) => !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path);

    private static bool IsFilesystemRoot(string path)
    {
        var fullPath = Path.GetFullPath(path);
        return string.Equals(Path.GetPathRoot(fullPath), fullPath, StringComparison.OrdinalIgnoreCase);
    }
}
