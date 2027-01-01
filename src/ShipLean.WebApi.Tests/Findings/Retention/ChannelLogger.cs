using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace ShipLean.WebApi.Tests.Findings.Retention;

// Keeps each line so a test can await the next one: a pass of the retention service ends in exactly one.
public sealed class ChannelLogger<T> : ILogger<T>
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly Channel<(LogLevel Level, string Message)> _lines = Channel.CreateUnbounded<(LogLevel, string)>();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => _lines.Writer.TryWrite((logLevel, formatter(state, exception)));

    public async Task<(LogLevel Level, string Message)> NextAsync()
    {
        using var limit = new CancellationTokenSource(Limit);
        return await _lines.Reader.ReadAsync(limit.Token);
    }
}
