using System.Collections.Concurrent;

namespace ShipLean.Application.Features.Design;

// Per code host, when the design reader may ask it again after it answered with a rate limit. In memory and per process: a restart
// forgets it and the next read finds the limit again. Its own, not the commit queue's, because a feature may not use another's types.
public sealed class DesignHostPause
{
    // How long a rate limited host waits when it did not say. The reader's wait for the project that hit the limit is the same value.
    public static readonly TimeSpan DefaultWait = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan LongestWait = TimeSpan.FromHours(1);
    private static readonly TimeSpan Shortest = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<string, DateTimeOffset> _until = new(StringComparer.OrdinalIgnoreCase);

    // When the host may be asked again, or null when it is not paused at now.
    public DateTimeOffset? Until(string host, DateTimeOffset now)
        => _until.TryGetValue(host, out var until) && until > now ? until : null;

    // Pauses the host after a rate limit; retryIn is what the host said, if anything. Answers when it may be asked again.
    public DateTimeOffset Pause(string host, TimeSpan? retryIn, DateTimeOffset now)
    {
        var wait = retryIn is { } given ? Math.Clamp(given.Ticks, Shortest.Ticks, LongestWait.Ticks) : DefaultWait.Ticks;
        var until = now + TimeSpan.FromTicks(wait);
        return _until.AddOrUpdate(host, until, (_, existing) => existing > until ? existing : until);
    }
}
