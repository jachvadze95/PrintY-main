using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Results;
using Microsoft.Extensions.Options;
using PrintY.SlicerWorker.Processes;

namespace PrintY.SlicerWorker.Slicing;

/// <summary>
/// <see cref="ISlicer"/> on the PrusaSlicer CLI. Per job: copy the model from storage into a fresh job folder as
/// <c>input.{ext}</c>, run the slicer there with a fixed argument shape, store <c>output.gcode</c>, and delete the
/// folder, also on failure. Nothing from the request reaches the disk or the arguments except the validated extension;
/// the profile path comes from <see cref="ProfileCatalog"/>.
/// </summary>
public sealed class PrusaSlicer(
    IFileStorage storage,
    IProcessRunner processRunner,
    ProfileCatalog profiles,
    JobFolders jobFolders,
    IOptions<SlicerOptions> options,
    ILogger<PrusaSlicer> logger) : ISlicer
{
    public const string InputFileStem = "input";
    public const string OutputFileName = "output.gcode";

    private const int CopyBufferBytes = 81920;

    private static readonly SliceRequestValidator _validator = new();

    /// <summary>The only argument shape the worker ever passes to PrusaSlicer.</summary>
    public static IReadOnlyList<string> BuildArguments(string profilePath, string outputPath, string inputPath) =>
        ["--export-gcode", "--load", profilePath, "--output", outputPath, inputPath];

    public async Task<Result<SliceResult>> SliceAsync(SliceRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validation = _validator.Validate(request);
        if (!validation.IsValid)
        {
            return SlicerErrors.InvalidRequest(validation.Errors
                .GroupBy(f => f.PropertyName, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).ToArray(), StringComparer.Ordinal));
        }

        if (!profiles.TryGetPath(request.ProfileName, out var profilePath))
        {
            return SlicerErrors.UnknownProfile(request.ProfileName);
        }

        var jobFolder = jobFolders.Create();
        try
        {
            return await SliceInFolderAsync(request, profilePath, jobFolder, cancellationToken);
        }
        finally
        {
            jobFolders.Delete(jobFolder);
        }
    }

    private async Task<Result<SliceResult>> SliceInFolderAsync(
        SliceRequest request, string profilePath, string jobFolder, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var inputPath = Path.Join(jobFolder, InputFileStem + Path.GetExtension(request.InputKey));
        var copied = await CopyInputAsync(request.InputKey, inputPath, settings.MaxInputBytes, cancellationToken);
        if (copied.IsFailure)
        {
            return copied.Error;
        }

        var outputPath = Path.Join(jobFolder, OutputFileName);
        var spec = new ProcessSpec(
            settings.ExecutablePath,
            BuildArguments(profilePath, outputPath, inputPath),
            jobFolder,
            settings.Timeout,
            settings.MaxCapturedChars);
        var outcome = await processRunner.RunAsync(spec, cancellationToken);

        if (outcome.TimedOut || outcome.ExitCode != 0)
        {
            SlicerLog.SlicerFailed(logger, outcome.ExitCode, outcome.TimedOut, outcome.Stdout, outcome.Stderr, outcome.OutputTruncated);
            return outcome.TimedOut ? SlicerErrors.TimedOut(settings.Timeout) : SlicerErrors.SlicerFailed(outcome.ExitCode);
        }

        SlicerLog.SlicerSucceeded(logger, outcome.ExitCode, outcome.Stdout, outcome.Stderr, outcome.OutputTruncated);
        return await StoreOutputAsync(request.OutputKey, outputPath, settings.MaxOutputBytes, cancellationToken);
    }

    private async Task<Result> CopyInputAsync(string key, string path, long maxBytes, CancellationToken cancellationToken)
    {
        var opened = await storage.OpenReadAsync(key, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        await using var source = opened.Value;
        await using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, CopyBufferBytes, useAsync: true);
        var buffer = new byte[CopyBufferBytes];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            total += read;
            if (total > maxBytes)
            {
                return SlicerErrors.InputTooLarge(maxBytes);
            }

            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        return Result.Success();
    }

    private async Task<Result<SliceResult>> StoreOutputAsync(string key, string path, long maxBytes, CancellationToken cancellationToken)
    {
        // A link is not accepted as output: it could point at any file the worker can read.
        var output = new FileInfo(path);
        if (!output.Exists || output.LinkTarget is not null)
        {
            return SlicerErrors.OutputMissing();
        }

        var checkedLength = output.Length;
        if (checkedLength > maxBytes)
        {
            return SlicerErrors.OutputTooLarge(maxBytes);
        }

        // A process left running after the slicer exited could still write to the file, so the read stops at the
        // checked length and the limit holds. ReadWrite sharing lets the file open even while such a writer holds it.
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, CopyBufferBytes, useAsync: true);
        await using var content = new BoundedReadStream(file, checkedLength);
        var saved = await storage.SaveAsync(key, content, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return new SliceResult(key, content.BytesRead);
    }
}
