using System.Reflection;
using BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace BuildingBlocks.UnitTests.Messaging;

public sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

/// <summary>Records log entries in memory.</summary>
public sealed class RecordingLogger : ILogger
{
    private readonly List<LogEntry> _entries = [];

    public IReadOnlyList<LogEntry> Entries
    {
        get
        {
            lock (_entries)
            {
                return [.. _entries];
            }
        }
    }

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (_entries)
        {
            _entries.Add(new LogEntry(logLevel, formatter(state, exception), exception));
        }
    }
}

/// <summary>Hands the same <see cref="RecordingLogger"/> to every category of a test host.</summary>
public sealed class RecordingLoggerProvider(RecordingLogger logger) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => logger;

    public void Dispose()
    {
    }
}

public sealed class ManualTimeProvider : TimeProvider
{
    private long _timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _timestamp;

    public void Advance(TimeSpan by) => _timestamp += by.Ticks;
}

public sealed class FakeCurrentUser(bool isAuthenticated, params string[] roles) : ICurrentUser
{
    public bool IsAuthenticated { get; } = isAuthenticated;

    public string? Subject { get; init; }

    public bool IsInRole(string role) => roles.Contains(role, StringComparer.Ordinal);
}

public static class TestEnvelopes
{
    /// <summary>
    /// An envelope whose caller awaits a <typeparamref name="TResponse"/>, as <c>InvokeAsync&lt;T&gt;</c> sets it (Wolverine
    /// keeps the setter internal), unlike a message from a queue.
    /// </summary>
    public static Envelope AwaitedBy<TResponse>(object message)
    {
        var envelope = new Envelope(message);
        typeof(Envelope).GetProperty("ResponseType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(envelope, typeof(TResponse));
        return envelope;
    }
}
