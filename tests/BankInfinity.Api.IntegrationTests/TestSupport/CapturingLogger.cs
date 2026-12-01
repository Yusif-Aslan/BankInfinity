// tests/BankInfinity.Api.IntegrationTests/TestSupport/CapturingLogger.cs
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Api.IntegrationTests.TestSupport;

/// <summary>Records every log entry so a test can assert that nothing was logged above a level.</summary>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    private readonly ConcurrentQueue<CapturedLogEntry> _entries = new();

    public IReadOnlyList<CapturedLogEntry> Entries => _entries.ToArray();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter) =>
        _entries.Enqueue(new CapturedLogEntry(logLevel, formatter(state, exception), exception));
}

internal sealed record CapturedLogEntry(LogLevel Level, string Message, Exception? Exception);
