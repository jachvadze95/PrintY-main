using BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace BuildingBlocks.UnitTests.Messaging;

public sealed class LoggingMiddlewareTests
{
    private readonly RecordingLogger _logger = new();
    private readonly Envelope _envelope = new(new CreateWidget("secret-name"));

    [Fact]
    public void Before_logs_the_message_type_being_handled()
    {
        LoggingMiddleware.Before(_envelope, _logger);

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.StartsWith("Handling ", entry.Message, StringComparison.Ordinal);
        Assert.Contains(_envelope.MessageType!, entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void After_logs_the_message_type_handled()
    {
        LoggingMiddleware.After(_envelope, _logger);

        var entry = Assert.Single(_logger.Entries);
        Assert.StartsWith("Handled ", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Message_body_is_never_logged()
    {
        LoggingMiddleware.Before(_envelope, _logger);

        Assert.DoesNotContain("secret-name", Assert.Single(_logger.Entries).Message, StringComparison.Ordinal);
    }
}
