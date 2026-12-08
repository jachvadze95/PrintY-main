using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;

namespace BuildingBlocks.Application.Messaging;

/// <summary>Start of a handler, measured with <see cref="TimeProvider.GetTimestamp"/>.</summary>
public sealed record HandlerStartTimestamp(long Value);

/// <summary>Warns when a handler takes longer than <see cref="MessagingPipelineOptions.SlowHandlerThreshold"/>.</summary>
public static class PerformanceMiddleware
{
    public static HandlerStartTimestamp Before(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return new HandlerStartTimestamp(timeProvider.GetTimestamp());
    }

    public static void After(
        HandlerStartTimestamp started,
        TimeProvider timeProvider,
        IOptions<MessagingPipelineOptions> options,
        Envelope envelope,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(started);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(envelope);

        var elapsed = timeProvider.GetElapsedTime(started.Value);
        var threshold = options.Value.SlowHandlerThreshold;
        if (elapsed > threshold)
        {
            PipelineLog.SlowHandler(
                logger,
                envelope.MessageType,
                envelope.Id,
                (long)elapsed.TotalMilliseconds,
                (long)threshold.TotalMilliseconds);
        }
    }
}
