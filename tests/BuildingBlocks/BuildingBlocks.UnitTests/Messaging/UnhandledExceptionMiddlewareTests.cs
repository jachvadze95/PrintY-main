using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace BuildingBlocks.UnitTests.Messaging;

public sealed class UnhandledExceptionMiddlewareTests
{
    private readonly RecordingLogger _logger = new();
    private readonly Envelope _envelope = new(new BreakWidget());
    private readonly InvalidOperationException _exception = new("Widget broke.");

    [Fact]
    public void Exception_is_logged_as_an_error()
    {
        UnhandledExceptionMiddleware.LogAndRethrow(_exception, _envelope, _logger);

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(_exception, entry.Exception);
    }

    [Fact]
    public void Cancellation_is_not_logged_as_an_error()
    {
        UnhandledExceptionMiddleware.LogAndRethrow(new OperationCanceledException(), _envelope, _logger);

        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public void Retry_of_the_same_message_is_not_logged_again()
    {
        var retry = new Envelope(new BreakWidget()) { Attempts = 2 };

        UnhandledExceptionMiddleware.LogAndRethrow(_exception, retry, _logger);

        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public void Rejected_message_is_not_logged_again_as_unhandled() =>
        Assert.Empty(LogAndCollect(new MessageRejectedException(nameof(BreakWidget), Error.Forbidden("Authorization.Forbidden", "No."))));

    [Fact]
    public void Filter_returns_false_so_the_exception_keeps_propagating() =>
        Assert.False(UnhandledExceptionMiddleware.LogAndRethrow(_exception, _envelope, _logger));

    private IReadOnlyList<LogEntry> LogAndCollect(Exception exception)
    {
        UnhandledExceptionMiddleware.LogAndRethrow(exception, _envelope, _logger);
        return _logger.Entries;
    }
}
