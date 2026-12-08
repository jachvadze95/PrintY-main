using BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;

namespace BuildingBlocks.UnitTests.Messaging;

public sealed class PerformanceMiddlewareTests
{
    private readonly RecordingLogger _logger = new();
    private readonly ManualTimeProvider _time = new();
    private readonly Envelope _envelope = new(new CreateWidget("gear"));
    private readonly IOptions<MessagingPipelineOptions> _options = Options.Create(
        new MessagingPipelineOptions { SlowHandlerThreshold = TimeSpan.FromMilliseconds(500) });

    [Fact]
    public void Handler_within_the_threshold_logs_nothing()
    {
        var started = PerformanceMiddleware.Before(_time);
        _time.Advance(TimeSpan.FromMilliseconds(500));

        PerformanceMiddleware.After(started, _time, _options, _envelope, _logger);

        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public void Handler_over_the_threshold_logs_a_warning_with_the_elapsed_time()
    {
        var started = PerformanceMiddleware.Before(_time);
        _time.Advance(TimeSpan.FromMilliseconds(750));

        PerformanceMiddleware.After(started, _time, _options, _envelope, _logger);

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("750 ms", entry.Message, StringComparison.Ordinal);
    }
}
