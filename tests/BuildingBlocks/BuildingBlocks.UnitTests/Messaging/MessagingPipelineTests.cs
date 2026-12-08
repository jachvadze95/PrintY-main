using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace BuildingBlocks.UnitTests.Messaging;

/// <summary>In-process Wolverine host (no transports, no database) running the generated pipeline end to end.</summary>
public sealed class MessagingPipelineFixture : IAsyncLifetime
{
    public RecordingLogger Logger { get; } = new();

    public IHost Host { get; private set; } = null!;

    public IMessageBus Bus => Host.Services.GetRequiredService<IMessageBus>();

    public async ValueTask InitializeAsync()
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton<ILoggerProvider>(new RecordingLoggerProvider(Logger));
        builder.Services.AddSingleton<ICurrentUser>(new FakeCurrentUser(isAuthenticated: true, "user"));
        builder.UseWolverine(opts =>
        {
            opts.Durability.Mode = DurabilityMode.MediatorOnly;
            opts.AddModulePipeline(typeof(CreateWidget).Assembly);
            opts.AddModulePipeline(typeof(CreateWidget).Assembly);
        });

        Host = builder.Build();
        await Host.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await Host.StopAsync();
        Host.Dispose();
    }
}

public sealed class MessagingPipelineTests(MessagingPipelineFixture fixture) : IClassFixture<MessagingPipelineFixture>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Valid_command_reaches_the_handler()
    {
        var result = await fixture.Bus.InvokeAsync<Result<int>>(new CreateWidget("gear"), _ct);

        Assert.Equal(4, result.Value);
    }

    [Fact]
    public async Task Invalid_command_returns_a_validation_failure_instead_of_throwing()
    {
        var result = await fixture.Bus.InvokeAsync<Result<int>>(new CreateWidget(""), _ct);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public async Task Command_requiring_a_missing_role_returns_a_forbidden_failure()
    {
        var result = await fixture.Bus.InvokeAsync<Result>(new DeleteWidget(7), _ct);

        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    public async Task Command_requiring_authentication_reaches_the_handler_for_a_signed_in_caller()
    {
        var result = await fixture.Bus.InvokeAsync<Result<string>>(new RenameWidget("cog"), _ct);

        Assert.Equal("cog", result.Value);
    }

    [Fact]
    public async Task Handler_exception_is_logged_and_still_propagates()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Bus.InvokeAsync<Result>(new BreakWidget(), _ct));

        Assert.Contains(
            fixture.Logger.Entries,
            e => e.Message.StartsWith("Unhandled exception for", StringComparison.Ordinal) && e.Exception?.Message == "Widget broke.");
    }

    [Fact]
    public async Task Pipeline_runs_once_although_two_modules_registered_it()
    {
        await fixture.Bus.InvokeAsync(new PingWidget(), _ct);

        Assert.Single(
            fixture.Logger.Entries,
            e => e.Message.StartsWith("Handling ", StringComparison.Ordinal) && e.Message.Contains(nameof(PingWidget), StringComparison.Ordinal));
    }
}
