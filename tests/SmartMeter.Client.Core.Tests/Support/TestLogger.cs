using Microsoft.Extensions.Logging;

namespace SmartMeter.Client.Core.Tests.Support;

public sealed class LogEntry
{
    public LogEntry(LogLevel level, string message)
    {
        Level = level;
        Message = message;
    }

    public LogLevel Level { get; }

    public string Message { get; }
}

// A pretend logger that keeps every message in a list,
// so a test can check that the right thing was logged.
public sealed class TestLogger<T> : ILogger<T>
{
    private readonly object _lock = new object();
    private readonly List<LogEntry> _entries = new List<LogEntry>();

    public List<LogEntry> Entries
    {
        get { lock (_lock) { return new List<LogEntry>(_entries); } }
    }

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        string message = formatter(state, exception);

        lock (_lock)
        {
            _entries.Add(new LogEntry(logLevel, message));
        }
    }

    public bool HasEntry(LogLevel level, string containing)
    {
        foreach (LogEntry entry in Entries)
        {
            if (entry.Level == level && entry.Message.Contains(containing, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
