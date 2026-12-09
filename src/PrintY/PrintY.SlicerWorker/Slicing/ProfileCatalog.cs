using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Options;

namespace PrintY.SlicerWorker.Slicing;

/// <summary>
/// The profile allow-list: the top-level <c>*.ini</c> files of <see cref="SlicerOptions.ProfileDirectory"/>, read once
/// at start (adding a profile needs a restart). A profile path always comes from this list, never from the name.
/// </summary>
public sealed class ProfileCatalog
{
    private const string ProfileExtension = ".ini";

    private readonly FrozenDictionary<string, string> _profiles;

    public ProfileCatalog(IOptions<SlicerOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _profiles = Directory
            .EnumerateFiles(options.Value.ProfileDirectory, "*", SearchOption.TopDirectoryOnly)
            .Where(file => string.Equals(Path.GetExtension(file), ProfileExtension, StringComparison.Ordinal))
            .Where(file => SliceRequestValidator.IsValidProfileName(Path.GetFileNameWithoutExtension(file)))
            .ToFrozenDictionary(file => Path.GetFileNameWithoutExtension(file), Path.GetFullPath, StringComparer.Ordinal);
    }

    public IReadOnlyCollection<string> Names => _profiles.Keys;

    public bool TryGetPath(string name, [NotNullWhen(true)] out string? path) => _profiles.TryGetValue(name, out path);
}
