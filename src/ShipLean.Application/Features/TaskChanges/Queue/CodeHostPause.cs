using System.Collections.Concurrent;

namespace ShipLean.Application.Features.TaskChanges.Queue;

// Per code host (github.com, gitlab.example.com), when ShipLean may next ask it for a commit after it answered with a rate
// limit. In memory and per process: a restart forgets it, and the next read finds the limit again. A singleton.
public sealed class CodeHostPause
{
    // The wait when the host said nothing about how long; and the longest wait taken from what it said.
    public static readonly TimeSpan DefaultWait = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan LongestWait = TimeSpan.FromHours(1);

    // A margin past the reset the host gave, against clock skew.
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<string, DateTimeOffset> _until = new(StringComparer.OrdinalIgnoreCase);

    // When the host may be asked again, or null when it is not paused at now.
    public DateTimeOffset? Until(string host, DateTimeOffset now)
        => _until.TryGetValue(host, out var until) && until > now ? until : null;

    // The hosts paused at now.
    public IReadOnlyList<string> Paused(DateTimeOffset now) => [.. _until.Where(p => p.Value > now).Select(p => p.Key)];

    // Pauses the host after a rate limit; retryIn is what the host said, if anything. Answers when it may be asked again.
    public DateTimeOffset Pause(string host, TimeSpan? retryIn, DateTimeOffset now)
    {
        var wait = retryIn is { } given ? Clamp(given + Margin) : DefaultWait;
        var until = now + wait;
        return _until.AddOrUpdate(host, until, (_, existing) => existing > until ? existing : until);
    }

    private static TimeSpan Clamp(TimeSpan wait)
    {
        if (wait < Margin)
        {
            return Margin;
        }

        return wait > LongestWait ? LongestWait : wait;
    }
}
