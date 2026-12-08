using Microsoft.Extensions.Logging;
using Wolverine;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Logs the start and end of every handler. Logs the message type and id only, never the message body,
/// which may carry personal data or keys (docs/standards/security.md). The end is logged however the handler ended:
/// completed, stopped by the pipeline (denied, invalid, failed Result) or thrown (the exception is logged first).
/// </summary>
public static class LoggingMiddleware
{
    public static void Before(Envelope envelope, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        PipelineLog.Handling(logger, envelope.MessageType, envelope.Id);
    }

    public static void After(Envelope envelope, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        PipelineLog.Handled(logger, envelope.MessageType, envelope.Id);
    }
}
