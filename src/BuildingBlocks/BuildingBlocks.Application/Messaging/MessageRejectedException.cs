using BuildingBlocks.Domain.Results;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// A message the pipeline denied or found invalid while no caller awaits its Result (it arrived from a queue or
/// transport). Thrown so the message is dead-lettered instead of dropped; never retried. The message carries the
/// message type and error code only, never the message body or field values.
/// </summary>
public sealed class MessageRejectedException : Exception
{
    public MessageRejectedException(string messageType, Error error)
        : base($"{messageType} was rejected by the messaging pipeline: {error?.Code}")
    {
        ArgumentNullException.ThrowIfNull(error);
        Error = error;
    }

    public Error Error { get; }
}
