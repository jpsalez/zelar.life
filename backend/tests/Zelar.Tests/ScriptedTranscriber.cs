using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Zelar.Api.Common;

namespace Zelar.Tests;

/// <summary>Transcritor com roteiro: guarda o que recebeu e responde o que o teste mandar.</summary>
public sealed class ScriptedTranscriber : ITranscriber
{
    public const string Heard = "Não quis comer e pediu para deitar.";

    public List<(string MimeType, byte[] Audio)> Received { get; } = [];

    /// <summary>Recebe o prazo da chamada.</summary>
    public Func<CancellationToken, Task<string>> Answer { get; set; } = _ => Task.FromResult(Heard);

    public async Task<string> TranscribeAsync(
        Stream audio, string mimeType, int? seconds, CancellationToken cancellationToken)
    {
        using var copy = new MemoryStream();
        await audio.CopyToAsync(copy, cancellationToken);
        lock (Received)
        {
            Received.Add((mimeType, copy.ToArray()));
        }

        return await Answer(cancellationToken);
    }

    public void Fail(Exception exception) => Answer = _ => Task.FromException<string>(exception);

    public void Say(string text) => Answer = _ => Task.FromResult(text);
}

public sealed class CapturedLogs : ILoggerProvider, ILogger
{
    public ConcurrentQueue<string> Lines { get; } = new();

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => Lines.Enqueue($"{formatter(state, exception)} {exception}");

    public void Dispose()
    {
    }
}
