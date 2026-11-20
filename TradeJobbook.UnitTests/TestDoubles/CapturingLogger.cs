using Microsoft.Extensions.Logging;

namespace TradeJobbook.UnitTests.TestDoubles;

/// <summary>Records log messages, including their named values (such as StoragePath), so tests can check them.</summary>
public sealed class CapturingLogger<T> : ILogger<T>
{
    public sealed record LogEntry(
        LogLevel Level,
        string Message,
        Exception? Exception,
        IReadOnlyDictionary<string, object?> Values);

    public List<LogEntry> Entries { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
            ? pairs.ToDictionary(pair => pair.Key, pair => pair.Value)
            : new Dictionary<string, object?>();

        Entries.Add(new LogEntry(logLevel, formatter(state, exception), exception, values));
    }
}
