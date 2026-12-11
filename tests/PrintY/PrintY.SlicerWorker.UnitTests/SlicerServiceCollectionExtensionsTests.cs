using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using PrintY.SlicerWorker.Processes;
using PrintY.SlicerWorker.Slicing;
using PrintY.SlicerWorker.UnitTests.TestSupport;

namespace PrintY.SlicerWorker.UnitTests;

public sealed class SlicerServiceCollectionExtensionsTests : IDisposable
{
    private readonly SlicerHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    [Fact]
    public async Task The_worker_starts_with_valid_options_and_resolves_the_prusa_slicer()
    {
        using var host = BuildHost([]);

        await host.StartAsync(TestContext.Current.CancellationToken);

        Assert.IsType<PrusaSlicer>(host.Services.GetRequiredService<ISlicer>());
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    public static TheoryData<string, string> InvalidSettings => new()
    {
        { "Slicer:ExecutablePath", "" },
        { "Slicer:ExecutablePath", "prusa-slicer" },
        { "Slicer:ExecutablePath", Path.Join(Path.GetTempPath(), "printverse-missing", "prusa-slicer") },
        { "Slicer:ProfileDirectory", "profiles" },
        { "Slicer:ProfileDirectory", Path.Join(Path.GetTempPath(), "printverse-missing", "profiles") },
        { "Slicer:WorkRoot", "work" },
        { "Slicer:WorkRoot", Path.GetPathRoot(Path.GetTempPath())! },
        { "Slicer:Timeout", "00:00:00" },
        { "Slicer:MaxInputBytes", "0" },
        { "Slicer:MaxOutputBytes", "-1" },
        { "Slicer:MaxCapturedChars", "0" },
    };

    [Theory]
    [MemberData(nameof(InvalidSettings))]
    public async Task The_worker_does_not_start_with_invalid_options(string key, string value)
    {
        using var host = BuildHost(new Dictionary<string, string?> { [key] = value });

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_worker_does_not_start_when_the_process_runner_cannot_be_created()
    {
        // What a refused prctl or an unsupported OS does: the runner's constructor throws.
        using var host = BuildHost([], services => services.AddSingleton<IProcessRunner>(_ => throw new InvalidOperationException("containment refused")));

        await Assert.ThrowsAsync<InvalidOperationException>(() => host.StartAsync(TestContext.Current.CancellationToken));
    }

    private IHost BuildHost(Dictionary<string, string?> overrides, Action<IServiceCollection>? configure = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Slicer:ExecutablePath"] = _harness.Options.ExecutablePath,
            ["Slicer:ProfileDirectory"] = _harness.Options.ProfileDirectory,
            ["Slicer:WorkRoot"] = _harness.Options.WorkRoot,
            ["FileStorage:Local:RootPath"] = Path.Join(_harness.Root, "storage"),
        });
        builder.Configuration.AddInMemoryCollection(overrides);
        configure?.Invoke(builder.Services);
        builder.Services.AddSlicer(builder.Configuration);
        return builder.Build();
    }
}
