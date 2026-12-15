using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Runtime.Handlers;
using Wolverine.Tracking;

namespace BuildingBlocks.UnitTests.Messaging;

/// <summary>In-process Wolverine host (no transports, no database) running the generated pipeline end to end.</summary>
public static class PipelineHost
{
    public static IHost Build(ICurrentUser? currentUser, RecordingLogger logger, Action<WolverineOptions>? configure = null)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton<ILoggerProvider>(new RecordingLoggerProvider(logger));
        builder.Services.AddSingleton<HandlerProbe>();
        if (currentUser is not null)
        {
            builder.Services.AddSingleton(currentUser);
        }

        builder.UseWolverine(opts =>
        {
            // Solo rather than MediatorOnly: cascaded and published messages need local queues; no message store is used.
            opts.Durability.Mode = DurabilityMode.Solo;
            opts.AddModulePipeline(typeof(CreateWidget).Assembly);
            opts.AddModulePipeline(typeof(CreateWidget).Assembly);
            configure?.Invoke(opts);
        });

        // Registered after UseWolverine, so it runs once the Wolverine runtime has started (#259).
        builder.Services.AddHostedService<HandlerChainCompiler>();

        return builder.Build();
    }
}

/// <summary>
/// Compiles every handler chain while the host starts (#259). Wolverine generates and compiles a chain the first
/// time its message type is handled, and the first compile in a process pays Roslyn's cold start: under a second
/// on an idle machine, over 7 s on two busy cores. Tests that track activity wait 5 s by default, so on a busy CI
/// runner that compile could exhaust the window before the handler ran. Compiling at start keeps code generation
/// out of every test's tracked window; the pipeline each test exercises is the same generated code.
/// </summary>
public sealed class HandlerChainCompiler(HandlerGraph handlers) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var chain in handlers.Chains)
        {
            handlers.HandlerFor(chain.MessageType);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class MessagingPipelineFixture : IAsyncLifetime
{
    public RecordingLogger Logger { get; } = new();

    public IHost Host { get; private set; } = null!;

    public IMessageBus Bus => Host.Services.GetRequiredService<IMessageBus>();

    public HandlerProbe Probe => Host.Services.GetRequiredService<HandlerProbe>();

    public async ValueTask InitializeAsync()
    {
        Host = PipelineHost.Build(new FakeCurrentUser(isAuthenticated: true, "user"), Logger);
        await Host.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await Host.StopAsync();
        Host.Dispose();
    }
}

/// <summary>Caller: authenticated, role "user" only. Each test uses message values no other test sends.</summary>
public sealed class MessagingPipelineTests(MessagingPipelineFixture fixture) : IClassFixture<MessagingPipelineFixture>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Valid_command_reaches_the_handler()
    {
        var result = await fixture.Bus.InvokeAsync<Result<int>>(new CreateWidget("gear"), _ct);

        Assert.Equal(4, result.Value);
        Assert.Contains(new CreateWidget("gear"), fixture.Probe.Handled);
    }

    [Fact]
    public async Task Invalid_command_returns_a_validation_failure_and_the_handler_does_not_run()
    {
        var result = await fixture.Bus.InvokeAsync<Result<int>>(new CreateWidget(""), _ct);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.DoesNotContain(new CreateWidget(""), fixture.Probe.Handled);
    }

    [Fact]
    public async Task Command_requiring_a_missing_role_returns_forbidden_and_the_handler_does_not_run()
    {
        var result = await fixture.Bus.InvokeAsync<Result>(new DeleteWidget(7), _ct);

        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
        Assert.DoesNotContain(fixture.Probe.Handled, m => m is DeleteWidget);
    }

    [Fact]
    public async Task Command_requiring_authentication_reaches_the_handler_for_a_signed_in_caller()
    {
        var result = await fixture.Bus.InvokeAsync<Result<string>>(new RenameWidget("cog"), _ct);

        Assert.Equal("cog", result.Value);
        Assert.Contains(new RenameWidget("cog"), fixture.Probe.Handled);
    }

    [Fact]
    public async Task Valid_cascading_command_runs_the_handler_and_the_cascaded_handler()
    {
        var (_, result) = await fixture.Host.InvokeMessageAndWaitAsync<Result>(new ShipWidget("crate"));

        Assert.True(result!.IsSuccess);
        Assert.Contains(new WidgetShipped("crate"), fixture.Probe.Handled);
    }

    [Fact]
    public async Task Invalid_cascading_command_runs_neither_the_handler_nor_the_cascaded_handler()
    {
        var (session, result) = await fixture.Host.InvokeMessageAndWaitAsync<Result>(new ShipWidget(""));

        Assert.Equal(ErrorType.Validation, result!.Error.Type);
        Assert.DoesNotContain(new ShipWidget(""), fixture.Probe.Handled);
        Assert.DoesNotContain(new WidgetShipped(""), fixture.Probe.Handled);
        Assert.Empty(session.Executed.MessagesOf<WidgetShipped>());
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
    public async Task Denied_message_from_a_queue_is_dead_lettered_and_the_handler_does_not_run()
    {
        var session = await fixture.Host.TrackActivity().DoNotAssertOnExceptionsDetected().PublishMessageAndWaitAsync(new DeleteWidget(8));

        Assert.Single(session.MovedToErrorQueue.MessagesOf<DeleteWidget>());
        Assert.DoesNotContain(new DeleteWidget(8), fixture.Probe.Handled);
    }

    [Fact]
    public async Task Invalid_message_from_a_queue_is_dead_lettered_and_the_handler_does_not_run()
    {
        var session = await fixture.Host.TrackActivity().DoNotAssertOnExceptionsDetected().PublishMessageAndWaitAsync(new ShipWidget(""));

        Assert.Single(session.MovedToErrorQueue.MessagesOf<ShipWidget>());
        Assert.DoesNotContain(new ShipWidget(""), fixture.Probe.Handled);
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

/// <summary>Hosts built per test: other callers and misconfigurations.</summary>
public sealed class MessagingPipelineHostTests
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;
    private readonly RecordingLogger _logger = new();

    [Fact]
    public async Task Anonymous_caller_gets_unauthorized_and_the_handler_does_not_run()
    {
        using var host = PipelineHost.Build(new FakeCurrentUser(isAuthenticated: false), _logger);
        await host.StartAsync(_ct);

        var result = await host.Services.GetRequiredService<IMessageBus>().InvokeAsync<Result<string>>(new RenameWidget("cog"), _ct);

        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        Assert.Empty(host.Services.GetRequiredService<HandlerProbe>().Handled);
        await host.StopAsync(_ct);
    }

    [Fact]
    public async Task Anonymous_caller_runs_neither_a_cascading_handler_nor_its_cascaded_handler()
    {
        using var host = PipelineHost.Build(new FakeCurrentUser(isAuthenticated: false), _logger);
        await host.StartAsync(_ct);

        var (session, result) = await host.InvokeMessageAndWaitAsync<Result>(new ShipWidget("crate"));

        Assert.Equal(ErrorType.Unauthorized, result!.Error.Type);
        Assert.Empty(host.Services.GetRequiredService<HandlerProbe>().Handled);
        Assert.Empty(session.Executed.MessagesOf<WidgetShipped>());
        await host.StopAsync(_ct);
    }

    [Fact]
    public async Task Host_without_a_current_user_fails_instead_of_running_a_protected_handler()
    {
        using var host = PipelineHost.Build(currentUser: null, _logger);

        // In this test host the failure comes from StartAsync, where HandlerChainCompiler builds the chains (#259);
        // a production host fails on the first protected message instead. Either way no handler runs.
        var exception = await Record.ExceptionAsync(async () =>
        {
            await host.StartAsync(_ct);
            await host.Services.GetRequiredService<IMessageBus>().InvokeAsync<Result<string>>(new RenameWidget("cog"), _ct);
        });

        Assert.Contains(nameof(ICurrentUser), exception?.ToString(), StringComparison.Ordinal);
        Assert.Empty(host.Services.GetRequiredService<HandlerProbe>().Handled);
    }

    [Theory]
    [InlineData(typeof(LaunchWidgetEndpoint))]
    [InlineData(typeof(DockWidgetEndpoint))]
    [InlineData(typeof(PaintWidgetEndpoint))]
    public async Task Protected_or_validated_message_with_a_handler_not_returning_result_fails_at_startup(Type handlerType)
    {
        using var host = PipelineHost.Build(
            new FakeCurrentUser(isAuthenticated: true),
            _logger,
            opts => opts.Discovery.IncludeType(handlerType));

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => host.StartAsync(_ct));

        Assert.Contains("does not return Result or Result<T>", exception.ToString(), StringComparison.Ordinal);
        Assert.Contains(handlerType.Name, exception.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Failed_result_no_caller_awaits_is_logged_as_a_warning_without_the_body()
    {
        using var host = PipelineHost.Build(new FakeCurrentUser(isAuthenticated: true), _logger);
        await host.StartAsync(_ct);

        await host.TrackActivity().PublishMessageAndWaitAsync(new InspectWidget("secret-name"));

        var entry = Assert.Single(_logger.Entries, e => e.Message.StartsWith("Failed result for", StringComparison.Ordinal));
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains(nameof(InspectWidget), entry.Message, StringComparison.Ordinal);
        Assert.Contains(InspectWidgetHandler.RejectedCode, entry.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(ErrorType.Conflict), entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-name", entry.Message, StringComparison.Ordinal);
        await host.StopAsync(_ct);
    }

    [Fact]
    public async Task Failed_result_returned_to_its_caller_is_not_logged_as_unawaited()
    {
        using var host = PipelineHost.Build(new FakeCurrentUser(isAuthenticated: true), _logger);
        await host.StartAsync(_ct);

        var result = await host.Services.GetRequiredService<IMessageBus>().InvokeAsync<Result>(new InspectWidget("gear"), _ct);

        Assert.Equal(InspectWidgetHandler.RejectedCode, result.Error.Code);
        Assert.DoesNotContain(_logger.Entries, e => e.Message.StartsWith("Failed result for", StringComparison.Ordinal));
        await host.StopAsync(_ct);
    }

    [Fact]
    public async Task Handler_stopped_by_the_pipeline_still_logs_handled()
    {
        using var host = PipelineHost.Build(new FakeCurrentUser(isAuthenticated: true, "user"), _logger);
        await host.StartAsync(_ct);

        await host.Services.GetRequiredService<IMessageBus>().InvokeAsync<Result>(new DeleteWidget(7), _ct);

        Assert.Single(
            _logger.Entries,
            e => e.Message.StartsWith("Handled ", StringComparison.Ordinal) && e.Message.Contains(nameof(DeleteWidget), StringComparison.Ordinal));
        await host.StopAsync(_ct);
    }
}
