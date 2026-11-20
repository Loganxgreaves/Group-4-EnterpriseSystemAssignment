using Microsoft.Extensions.Logging;

namespace SmartMeter.Server.Tests;

/// <summary>
/// Collects the text a handler logged so a test can assert on it.
/// A log line is otherwise invisible to a test, and several #14 requirements are about logging.
/// </summary>
public sealed class RecordingLogger<T> : ILogger<T>
{
    public List<string> Messages { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
}
