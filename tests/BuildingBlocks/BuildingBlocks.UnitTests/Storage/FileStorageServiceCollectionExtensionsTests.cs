using BuildingBlocks.Application.Storage;
using BuildingBlocks.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.UnitTests.Storage;

public sealed class FileStorageServiceCollectionExtensionsTests
{
    private static readonly string _absoluteRoot = Path.Combine(Path.GetTempPath(), "printverse-storage-config");

    [Fact]
    public void Without_a_provider_the_local_disk_adapter_is_registered()
    {
        using var provider = Build(new() { ["FileStorage:Local:RootPath"] = _absoluteRoot });

        Assert.IsType<LocalDiskFileStorage>(provider.GetRequiredService<IFileStorage>());
    }

    [Theory]
    [InlineData("Local")]
    [InlineData("local")]
    public void The_local_provider_name_selects_the_local_disk_adapter(string name)
    {
        using var provider = Build(new() { ["FileStorage:Provider"] = name, ["FileStorage:Local:RootPath"] = _absoluteRoot });

        Assert.IsType<LocalDiskFileStorage>(provider.GetRequiredService<IFileStorage>());
    }

    [Fact]
    public void An_unknown_provider_fails_at_registration()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Build(new() { ["FileStorage:Provider"] = "Dropbox" }));

        Assert.Contains("Dropbox", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_root_path_fails_options_validation()
    {
        using var provider = Build([]);

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IFileStorage>());
    }

    [Fact]
    public void A_relative_root_path_fails_options_validation()
    {
        using var provider = Build(new() { ["FileStorage:Local:RootPath"] = Path.Combine(".data", "files") });

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IFileStorage>());
    }

    [Fact]
    public void A_filesystem_root_as_root_path_fails_options_validation()
    {
        using var provider = Build(new() { ["FileStorage:Local:RootPath"] = Path.GetPathRoot(Path.GetTempPath()) });

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IFileStorage>());
    }

    [Fact]
    public void Root_path_is_validated_on_start()
    {
        using var provider = Build([]);

        var startupValidator = provider.GetRequiredService<IStartupValidator>();

        Assert.Throws<OptionsValidationException>(startupValidator.Validate);
    }

    private static ServiceProvider Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection().AddFileStorage(configuration).BuildServiceProvider();
    }
}
