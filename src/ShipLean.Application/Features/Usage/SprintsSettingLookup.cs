using Agoda.IoC.Core;
using Microsoft.Extensions.Logging;
using ShipLean.Contracts.Sprints;

namespace ShipLean.Application.Features.Usage;

// Whether a project has sprints on, for the analytics events, read through ISprintsGate and cached for 30 seconds: the setting can
// change, and the cache keeps many events a second from being one query each. A read that fails, or takes longer than ReadLimit, gives
// the last value read, or null when there is none, so the event goes without the property. That answer is cached too, so a database in
// trouble is not asked once per event. The limit is there because one dispatcher maps the events one at a time. At most 1000 projects
// are held.
[RegisterSingleton]
public sealed class SprintsSettingLookup(ISprintsGate sprints, TimeProvider time, ILogger<SprintsSettingLookup> logger)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan ReadLimit = TimeSpan.FromSeconds(2);

    private readonly LookupCache<Guid, bool?> _cache = new(time, Lifetime, 1000);

    // fresh: read past the cache, for an event that records a change of the setting. What is read replaces the cached value.
    public async Task<bool?> FindAsync(Guid projectId, bool fresh, CancellationToken cancellationToken)
    {
        if (!fresh && _cache.TryGet(projectId, out var cached))
        {
            return cached;
        }
        bool? enabled;
        try
        {
            using var reading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var read = sprints.IsEnabledAsync(projectId, reading.Token);
            // The limit does not rely on the read noticing its token.
            var first = await Task.WhenAny(read, Task.Delay(ReadLimit, time, reading.Token));
            await reading.CancelAsync(); // stops the timer, or the read that ran out of time
            cancellationToken.ThrowIfCancellationRequested();
            enabled = first == read ? await read : throw new TimeoutException($"No answer in {ReadLimit.TotalSeconds} s.");
        }
        catch (Exception problem) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(problem, "Reading the sprints setting of project {ProjectId} for analytics failed", projectId);
            enabled = _cache.TryGetLast(projectId, out var last) ? last : null;
        }
        _cache.Set(projectId, enabled);
        return enabled;
    }
}
