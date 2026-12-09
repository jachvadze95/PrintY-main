using BuildingBlocks.Testing.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PrintY.SlicerWorker.Slicing;

namespace PrintY.SlicerWorker.UnitTests.TestSupport;

/// <summary>
/// A <see cref="PrusaSlicer"/> on the in-memory storage fake and <see cref="FakeProcessRunner"/>, with a temp folder
/// holding one profile (<see cref="ProfileName"/>), the work root and a placeholder executable. Deleted on dispose.
/// </summary>
public sealed class SlicerHarness : IDisposable
{
    public const string ProfileName = "pla_0-2mm";
    public const string InputKey = "catalog/models/0193a1b2/v1.stl";
    public const string OutputKey = "slicing/gcode/0193a1b2/v1.gcode";
    public const long MaxInputBytes = 1024;
    public const long MaxOutputBytes = 2048;

    public SlicerHarness()
    {
        Root = Directory.CreateTempSubdirectory("printverse-slicer-").FullName;
        Options = new SlicerOptions
        {
            ExecutablePath = Path.Join(Root, "prusa-slicer"),
            ProfileDirectory = Directory.CreateDirectory(Path.Join(Root, "profiles")).FullName,
            WorkRoot = Directory.CreateDirectory(Path.Join(Root, "work")).FullName,
            Timeout = TimeSpan.FromMinutes(10),
            MaxInputBytes = MaxInputBytes,
            MaxOutputBytes = MaxOutputBytes,
        };
        File.WriteAllText(Options.ExecutablePath, string.Empty);
        ProfilePath = Path.Join(Options.ProfileDirectory, ProfileName + ".ini");
        File.WriteAllText(ProfilePath, "layer_height = 0.2");

        var options = Microsoft.Extensions.Options.Options.Create(Options);
        JobFolders = new JobFolders(options, NullLogger<JobFolders>.Instance);
        Profiles = new ProfileCatalog(options);
        HookedStorage = new HookedFileStorage(Storage);
        Slicer = new PrusaSlicer(HookedStorage, Runner, Profiles, JobFolders, options, NullLogger<PrusaSlicer>.Instance);
    }

    public string Root { get; }

    public SlicerOptions Options { get; }

    public string ProfilePath { get; }

    public InMemoryFileStorage Storage { get; } = new();

    /// <summary>What the slicer saves through: <see cref="Storage"/> with a hook before each save.</summary>
    public HookedFileStorage HookedStorage { get; }

    public FakeProcessRunner Runner { get; } = new();

    public JobFolders JobFolders { get; }

    public ProfileCatalog Profiles { get; }

    public PrusaSlicer Slicer { get; }

    public string[] JobFoldersLeft => Directory.GetFileSystemEntries(Options.WorkRoot);

    public static SliceRequest ValidRequest => new(InputKey, OutputKey, ProfileName);

    public async Task StoreModelAsync(long bytes, string key = InputKey)
    {
        var saved = await Storage.SaveAsync(key, new MemoryStream(new byte[bytes]), TestContext.Current.CancellationToken);
        Assert.True(saved.IsSuccess);
    }

    public async Task<byte[]?> ReadStoredAsync(string key)
    {
        var opened = await Storage.OpenReadAsync(key, TestContext.Current.CancellationToken);
        if (opened.IsFailure)
        {
            return null;
        }

        await using var stream = opened.Value;
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy, TestContext.Current.CancellationToken);
        return copy.ToArray();
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
