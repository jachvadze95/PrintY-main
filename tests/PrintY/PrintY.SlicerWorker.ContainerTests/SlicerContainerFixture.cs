using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Images;

namespace PrintY.SlicerWorker.ContainerTests;

/// <summary>
/// Builds the CI-only slice-test image once per test class. The image only ever exists on the daemon that builds it:
/// Testcontainers names it locally and removes it afterwards, and nothing here logs in to or pushes to a registry
/// (ADR 0020 point 4).
/// </summary>
public sealed class SlicerContainerFixture : IAsyncLifetime
{
    private static readonly TimeSpan _runLimit = TimeSpan.FromMinutes(5);

    private IFutureDockerImage? _image;

    public async ValueTask InitializeAsync()
    {
        var contextDirectory = Path.Join(AppContext.BaseDirectory, "Image");
        _image = new ImageFromDockerfileBuilder()
            .WithDockerfileDirectory(contextDirectory)
            .WithDockerfile("Dockerfile")
            .WithDeleteIfExists(true)
            .Build();
        await _image.CreateAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_image is IAsyncDisposable disposable)
        {
            await disposable.DisposeAsync();
        }
    }

    /// <summary>Runs one probe scenario to completion in a fresh container and returns what it printed.</summary>
    public async Task<ProbeRun> RunScenarioAsync(string scenario)
    {
        var probeDirectory = Path.Join(AppContext.BaseDirectory, "probe");
        await using var container = new ContainerBuilder(_image!)
            .WithBindMount(probeDirectory, "/probe", AccessMode.ReadOnly)
            .WithCommand(scenario)
            .WithAutoRemove(false)
            .Build();

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(_runLimit);
        await container.StartAsync(limit.Token);
        var exitCode = await container.GetExitCodeAsync(limit.Token);
        var (stdout, stderr) = await container.GetLogsAsync(ct: limit.Token);
        return new ProbeRun(exitCode, stdout, stderr);
    }
}

public sealed record ProbeRun(long ExitCode, string Stdout, string Stderr)
{
    public override string ToString() => $"exit code {ExitCode}{Environment.NewLine}stdout:{Environment.NewLine}{Stdout}{Environment.NewLine}stderr:{Environment.NewLine}{Stderr}";
}
