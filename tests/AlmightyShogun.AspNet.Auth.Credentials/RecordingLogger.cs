using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class RecordingLogger<T> : ILogger<T>
{
    public IReadOnlyList<LogEntry> Entries => [.. _entries];

    private readonly ConcurrentQueue<LogEntry> _entries = new();

    public bool IsEnabled(LogLevel logLevel) => true;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    )
    {
        _entries.Enqueue(new LogEntry(logLevel, formatter(state, exception), exception));
    }
}
