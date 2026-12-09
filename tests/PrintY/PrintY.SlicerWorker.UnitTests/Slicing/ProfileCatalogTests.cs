using PrintY.SlicerWorker.Slicing;
using PrintY.SlicerWorker.UnitTests.TestSupport;

namespace PrintY.SlicerWorker.UnitTests.Slicing;

public sealed class ProfileCatalogTests : IDisposable
{
    private readonly SlicerHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    [Fact]
    public void Only_top_level_ini_files_with_a_valid_name_become_profiles()
    {
        var profiles = _harness.Options.ProfileDirectory;
        File.WriteAllText(Path.Join(profiles, "petg.ini"), string.Empty);
        File.WriteAllText(Path.Join(profiles, "notes.txt"), string.Empty);
        File.WriteAllText(Path.Join(profiles, "old.ini.bak"), string.Empty);
        File.WriteAllText(Path.Join(profiles, "with space.ini"), string.Empty);
        File.WriteAllText(Path.Join(profiles, "upper.INI"), string.Empty);
        File.WriteAllText(Path.Join(Directory.CreateDirectory(Path.Join(profiles, "nested")).FullName, "deep.ini"), string.Empty);

        var catalog = new ProfileCatalog(Microsoft.Extensions.Options.Options.Create(_harness.Options));

        Assert.Equal(["petg", SlicerHarness.ProfileName], catalog.Names.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_profile_resolves_to_the_absolute_path_of_its_file()
    {
        Assert.True(_harness.Profiles.TryGetPath(SlicerHarness.ProfileName, out var path));
        Assert.Equal(_harness.ProfilePath, path);
    }
}
