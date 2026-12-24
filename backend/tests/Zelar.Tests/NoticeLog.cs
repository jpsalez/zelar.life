using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Zelar.Tests;

/// <summary>Guarda os avisos que o <c>Notifier</c> registra enquanto não há Caixa de entrada.</summary>
public sealed class NoticeLog : ILoggerProvider, ILogger
{
    private readonly ConcurrentQueue<string> _messages = new();

    /// <summary>O nome de cada aviso, na ordem.</summary>
    public string[] Notices => [.. _messages.Select(message => message.Split(' ')[0])];

    public ILogger CreateLogger(string categoryName) => categoryName == "Notifier" ? this : Silent;

    private static ILogger Silent => Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => _messages.Enqueue(formatter(state, exception));

    public void Dispose()
    {
    }
}
