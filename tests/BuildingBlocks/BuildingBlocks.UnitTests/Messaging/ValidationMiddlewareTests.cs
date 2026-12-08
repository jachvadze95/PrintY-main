using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;
using FluentValidation;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace BuildingBlocks.UnitTests.Messaging;

public sealed class ValidationMiddlewareTests
{
    private static readonly IValidator<CreateWidget>[] _validators = [new CreateWidgetValidator()];

    private static readonly Envelope _awaited = TestEnvelopes.AwaitedBy<Result<int>>(new CreateWidget(""));

    private readonly RecordingLogger _logger = new();

    [Fact]
    public async Task Valid_message_continues_without_a_response()
    {
        var (continuation, outgoing) = await ValidationMiddleware<CreateWidget, Result<int>>.BeforeAsync(
            new CreateWidget("gear"), _awaited, _validators, _logger, TestContext.Current.CancellationToken);

        Assert.Equal(HandlerContinuation.Continue, continuation);
        Assert.Empty(outgoing);
    }

    [Fact]
    public async Task Invalid_message_stops_with_a_failed_result_carrying_field_errors()
    {
        var (continuation, outgoing) = await ValidationMiddleware<CreateWidget, Result<int>>.BeforeAsync(
            new CreateWidget(""), _awaited, _validators, _logger, TestContext.Current.CancellationToken);

        Assert.Equal(HandlerContinuation.Stop, continuation);
        var result = Assert.IsType<Result<int>>(Assert.Single(outgoing));
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Validation.Failed", result.Error.Code);
        Assert.Contains(nameof(CreateWidget.Name), result.Error.FieldErrors.Keys);
    }

    [Fact]
    public async Task Invalid_message_with_a_non_generic_result_response_returns_a_failed_result()
    {
        var (_, outgoing) = await ValidationMiddleware<CreateWidget, Result>.BeforeAsync(
            new CreateWidget(""), TestEnvelopes.AwaitedBy<Result>(new CreateWidget("")), _validators, _logger, TestContext.Current.CancellationToken);

        var result = Assert.IsType<Result>(Assert.Single(outgoing));
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public async Task Invalid_message_no_caller_awaits_is_rejected_for_dead_lettering()
    {
        var exception = await Assert.ThrowsAsync<MessageRejectedException>(() => ValidationMiddleware<CreateWidget, Result<int>>.BeforeAsync(
            new CreateWidget(""), new Envelope(new CreateWidget("")), _validators, _logger, TestContext.Current.CancellationToken));

        Assert.Equal(ErrorType.Validation, exception.Error.Type);
    }

    [Fact]
    public async Task Invalid_message_logs_a_warning_with_the_field_names()
    {
        await ValidationMiddleware<CreateWidget, Result<int>>.BeforeAsync(
            new CreateWidget(""), _awaited, _validators, _logger, TestContext.Current.CancellationToken);

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains(nameof(CreateWidget.Name), entry.Message, StringComparison.Ordinal);
    }
}
