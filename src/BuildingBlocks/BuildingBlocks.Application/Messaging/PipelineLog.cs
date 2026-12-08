using BuildingBlocks.Domain.Results;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Application.Messaging;

/// <summary>Source-generated log messages of the middleware pipeline. Message bodies are never logged.</summary>
internal static partial class PipelineLog
{
    [LoggerMessage(EventId = 1000, Level = LogLevel.Information, Message = "Handling {MessageType} {MessageId}")]
    public static partial void Handling(ILogger logger, string? messageType, Guid messageId);

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Handled {MessageType} {MessageId}")]
    public static partial void Handled(ILogger logger, string? messageType, Guid messageId);

    [LoggerMessage(
        EventId = 1002,
        Level = LogLevel.Warning,
        Message = "Slow handler for {MessageType} {MessageId}: {ElapsedMilliseconds} ms (threshold {ThresholdMilliseconds} ms)")]
    public static partial void SlowHandler(
        ILogger logger, string? messageType, Guid messageId, long elapsedMilliseconds, long thresholdMilliseconds);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "Validation failed for {MessageType} on {InvalidFields}")]
    public static partial void ValidationFailed(ILogger logger, string messageType, IEnumerable<string> invalidFields);

    [LoggerMessage(EventId = 1004, Level = LogLevel.Warning, Message = "Authorization denied for {MessageType}: {ErrorCode}")]
    public static partial void AuthorizationDenied(ILogger logger, string messageType, string errorCode);

    [LoggerMessage(EventId = 1005, Level = LogLevel.Error, Message = "Unhandled exception for {MessageType} {MessageId}")]
    public static partial void UnhandledException(ILogger logger, Exception exception, string? messageType, Guid messageId);

    [LoggerMessage(
        EventId = 1006,
        Level = LogLevel.Warning,
        Message = "Failed result for {MessageType} {MessageId} with no caller awaiting it: {ErrorType} {ErrorCode}")]
    public static partial void FailedResultNotAwaited(
        ILogger logger, string? messageType, Guid messageId, ErrorType errorType, string errorCode);
}
