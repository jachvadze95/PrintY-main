namespace BuildingBlocks.Application.Messaging;

public sealed class MessagingPipelineOptions
{
    /// <summary>Handlers slower than this are logged as a warning by <see cref="PerformanceMiddleware"/>.</summary>
    public TimeSpan SlowHandlerThreshold { get; set; } = TimeSpan.FromMilliseconds(500);
}
