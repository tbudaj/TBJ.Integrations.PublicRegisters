using Microsoft.Extensions.Logging;

namespace TBJ.Integrations.PublicRegisters.Tests.Helpers;

/// <summary>Captures every log entry (category, level, formatted message) for assertions.</summary>
internal sealed class CapturingLoggerFactory : ILoggerFactory
{
    public List<LogEntry> Entries { get; } = [];

    public void AddProvider(ILoggerProvider provider)
    {
    }

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, Entries);

    public void Dispose()
    {
    }

    public sealed record LogEntry(string Category, LogLevel Level, string Message);

    private sealed class CapturingLogger(string category, List<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => entries.Add(new LogEntry(category, logLevel, formatter(state, exception)));
    }
}
