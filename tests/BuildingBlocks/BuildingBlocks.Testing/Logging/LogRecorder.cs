using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Testing.Logging;

/// <summary>
/// Logger provider that records every message, exception and log scope of a host, so a test can assert what reaches logs.
/// Register it and set the minimum level to <see cref="LogLevel.Trace"/> to see everything.
/// </summary>
public sealed class LogRecorder : ILoggerProvider
{
    private readonly Lock _lock = new();
    private readonly List<string> _messages = [];
    private readonly List<string> _scopes = [];

    /// <summary>Rendered messages, each followed by its exception text if any.</summary>
    public IReadOnlyList<string> Messages
    {
        get
        {
            lock (_lock)
            {
                return [.. _messages];
            }
        }
    }

    /// <summary>Log scopes, rendered as <c>key=value</c> pairs when the scope state is structured.</summary>
    public IReadOnlyList<string> Scopes
    {
        get
        {
            lock (_lock)
            {
                return [.. _scopes];
            }
        }
    }

    /// <summary>Every recorded message and scope as one text.</summary>
    public string AllText => string.Join('\n', Messages.Concat(Scopes));

    public ILogger CreateLogger(string categoryName) => new RecordingLogger(this, categoryName);

    public void Dispose()
    {
    }

    private void Add(List<string> target, string text)
    {
        lock (_lock)
        {
            target.Add(text);
        }
    }

    private static string Render(object? state) => state switch
    {
        IEnumerable<KeyValuePair<string, object?>> pairs => string.Join("; ", pairs.Select(pair => $"{pair.Key}={pair.Value}")),
        _ => state?.ToString() ?? string.Empty,
    };

    private sealed class RecordingLogger(LogRecorder recorder, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            recorder.Add(recorder._scopes, $"{category}: {Render(state)}");
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            recorder.Add(
                recorder._messages,
                $"{category} [{logLevel}] {formatter(state, exception)} {Render(state)} {exception}");
        }
    }
}
