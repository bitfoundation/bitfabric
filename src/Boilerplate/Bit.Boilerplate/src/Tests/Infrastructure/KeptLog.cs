using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Boilerplate.Tests.Infrastructure;

/// <summary>The warnings and errors a test server logs, each with what its scopes carry.</summary>
public sealed class KeptLog : ILoggerProvider, ISupportExternalScope, ILogger
{
    private IExternalScopeProvider scopes = new LoggerExternalScopeProvider();

    public ConcurrentQueue<string> Entries { get; } = [];

    public ILogger CreateLogger(string categoryName) => this;

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => scopes = scopeProvider;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => scopes.Push(state);

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        List<string> entry = [formatter(state, exception), $"{exception}"];

        scopes.ForEachScope((scope, lines) => lines.Add(scope is IEnumerable<KeyValuePair<string, object?>> values ? string.Join(", ", values) : $"{scope}"), entry);

        Entries.Enqueue(string.Join(Environment.NewLine, entry));
    }

    public void Dispose() { }
}
