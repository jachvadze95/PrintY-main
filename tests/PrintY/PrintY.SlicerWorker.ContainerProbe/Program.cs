using System.Globalization;
using System.Text;
using BuildingBlocks.Testing.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PrintY.SlicerWorker.Processes;
using PrintY.SlicerWorker.Slicing;

// Runs one scenario inside the slice-test container (PrintY.SlicerWorker.ContainerTests/Image) and exits 0 when it
// held. Every scenario uses the worker's real PrusaSlicer adapter, JobFolders and ProcessRunner on the real PrusaSlicer
// CLI; only the file storage is the in-memory fake. Paths are the ones the Dockerfile creates.
//   slice            slices the sample cube; the stored G-code is non-empty and has movement commands
//   symlink-output   the slicer's output replaced by a symlink to another file is refused, and nothing is stored
//   purge-links      PurgeStale deletes a stale job folder, leaves a GUID-named symlink and its target in place
const string SlicerExecutable = "/opt/prusa-slicer/AppRun";
const string ProfileDirectory = "/opt/slicer-test/profiles";
const string CubePath = "/opt/slicer-test/samples/cube-20mm.stl";
const string WorkRoot = "/work";
const string ProfileName = "test-profile";
const string InputKey = "catalog/models/cube/v1.stl";
const string OutputKey = "slicing/gcode/cube/v1.gcode";

if (args is not [var scenario])
{
    return Fail("usage: <slice|symlink-output|purge-links>");
}

try
{
    var failure = scenario switch
    {
        "slice" => await SliceAsync(),
        "symlink-output" => await SymlinkOutputAsync(),
        "purge-links" => PurgeLinks(),
        _ => $"unknown scenario '{scenario}'",
    };
    if (failure is not null)
    {
        return Fail(failure);
    }

    Console.WriteLine($"PASS {scenario}");
    return 0;
}
catch (Exception ex)
{
    return Fail(ex.ToString());
}

static int Fail(string message)
{
    Console.Error.WriteLine($"FAIL {message}");
    return 1;
}

static SlicerOptions NewOptions() => new()
{
    ExecutablePath = SlicerExecutable,
    ProfileDirectory = ProfileDirectory,
    WorkRoot = WorkRoot,
    Timeout = TimeSpan.FromMinutes(2),
};

static async Task<(PrusaSlicer Slicer, InMemoryFileStorage Storage)> NewSlicerAsync(Func<IProcessRunner, IProcessRunner> wrapRunner)
{
    var options = Options.Create(NewOptions());
    var storage = new InMemoryFileStorage();
    var saved = await storage.SaveAsync(InputKey, new MemoryStream(await File.ReadAllBytesAsync(CubePath)), CancellationToken.None);
    if (saved.IsFailure)
    {
        throw new InvalidOperationException($"The sample could not be stored: {saved.Error.Code}");
    }

    IProcessRunner runner = wrapRunner(new ProcessRunner(TimeProvider.System, NullLogger<ProcessRunner>.Instance));
    var slicer = new PrusaSlicer(
        storage,
        runner,
        new ProfileCatalog(options),
        new JobFolders(options, NullLogger<JobFolders>.Instance),
        options,
        NullLogger<PrusaSlicer>.Instance);
    return (slicer, storage);
}

static async Task<string?> ReadStoredAsync(InMemoryFileStorage storage)
{
    var opened = await storage.OpenReadAsync(OutputKey, CancellationToken.None);
    if (opened.IsFailure)
    {
        return null;
    }

    await using var stream = opened.Value;
    using var reader = new StreamReader(stream, Encoding.UTF8);
    return await reader.ReadToEndAsync();
}

static string? WorkRootNotEmpty() =>
    Directory.GetFileSystemEntries(WorkRoot) is { Length: > 0 } left
        ? $"The work root still holds {string.Join(", ", left)}."
        : null;

static async Task<string?> SliceAsync()
{
    if (Environment.UserName == "root" || Environment.IsPrivilegedProcess)
    {
        return "The slice must run as a non-root user.";
    }

    var (slicer, storage) = await NewSlicerAsync(runner => runner);
    var result = await slicer.SliceAsync(new SliceRequest(InputKey, OutputKey, ProfileName), CancellationToken.None);
    if (result.IsFailure)
    {
        return $"The slice failed: {result.Error.Code} {result.Error.Message}";
    }

    var gcode = await ReadStoredAsync(storage);
    if (string.IsNullOrWhiteSpace(gcode))
    {
        return "No G-code was stored, or it is empty.";
    }

    var moves = gcode.Split('\n').Count(line => line.StartsWith("G0 ", StringComparison.Ordinal) || line.StartsWith("G1 ", StringComparison.Ordinal));
    if (moves == 0)
    {
        return "The G-code has no G0 or G1 movement commands.";
    }

    if (result.Value.OutputBytes != Encoding.UTF8.GetByteCount(gcode))
    {
        return $"The reported size {result.Value.OutputBytes} is not the stored size.";
    }

    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"G-code: {result.Value.OutputBytes} bytes, {moves} movement lines"));
    return WorkRootNotEmpty();
}

static async Task<string?> SymlinkOutputAsync()
{
    const string Decoy = "/tmp/decoy.gcode";
    await File.WriteAllTextAsync(Decoy, "G1 X1 Y1 ; a file the slicer did not write\n");

    var runner = new LinkingRunner(Decoy);
    var (slicer, storage) = await NewSlicerAsync(inner =>
    {
        runner.Inner = inner;
        return runner;
    });

    var result = await slicer.SliceAsync(new SliceRequest(InputKey, OutputKey, ProfileName), CancellationToken.None);
    if (runner.ExitCode != 0)
    {
        return $"The real slicer must succeed before its output is swapped; it exited with {runner.ExitCode}.";
    }

    if (result.IsSuccess)
    {
        return "An output path that is a symlink was accepted.";
    }

    if (result.Error.Code != SlicerErrors.OutputMissing().Code)
    {
        return $"Expected {SlicerErrors.OutputMissing().Code}, got {result.Error.Code}.";
    }

    if (await ReadStoredAsync(storage) is not null)
    {
        return "Something was stored although the output was a symlink.";
    }

    return WorkRootNotEmpty();
}

static string? PurgeLinks()
{
    var stale = Path.Join(WorkRoot, Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(stale);
    File.WriteAllText(Path.Join(stale, "input.stl"), "left by a crash");

    var outside = Directory.CreateDirectory(Path.Join("/tmp", "purge-target-" + Guid.NewGuid().ToString("N"))).FullName;
    var precious = Path.Join(outside, "precious.txt");
    File.WriteAllText(precious, "must survive");
    var link = Path.Join(WorkRoot, Guid.NewGuid().ToString("N"));
    Directory.CreateSymbolicLink(link, outside);

    var keep = Path.Join(WorkRoot, "not-a-job-folder");
    Directory.CreateDirectory(keep);

    var options = Options.Create(NewOptions());
    var purged = new JobFolders(options, NullLogger<JobFolders>.Instance).PurgeStale();

    if (purged != 1 || Directory.Exists(stale))
    {
        return $"Expected only the stale folder to be purged; purged {purged}, stale folder exists: {Directory.Exists(stale)}.";
    }

    if (!new DirectoryInfo(link).Attributes.HasFlag(FileAttributes.ReparsePoint) || new DirectoryInfo(link).LinkTarget is null)
    {
        return "The symlink was removed or replaced.";
    }

    if (!File.Exists(precious))
    {
        return "The purge followed the link and deleted a file in its target.";
    }

    if (!Directory.Exists(keep))
    {
        return "A folder that is not a job folder was deleted.";
    }

    return null;
}

/// <summary>Runs the real runner, then swaps the G-code the slicer wrote for a symlink to another file.</summary>
internal sealed class LinkingRunner(string target) : IProcessRunner
{
    public IProcessRunner? Inner { get; set; }

    public int ExitCode { get; private set; } = -1;

    public async Task<ProcessOutcome> RunAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        var outcome = await Inner!.RunAsync(spec, cancellationToken);
        ExitCode = outcome.ExitCode;
        var output = Path.Join(spec.WorkingDirectory, PrusaSlicer.OutputFileName);
        if (outcome.ExitCode == 0 && File.Exists(output))
        {
            File.Delete(output);
            File.CreateSymbolicLink(output, target);
        }

        return outcome;
    }
}
