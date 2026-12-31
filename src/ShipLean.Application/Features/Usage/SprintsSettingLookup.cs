using Agoda.IoC.Core;
using Microsoft.Extensions.Logging;
using ShipLean.Contracts.Sprints;

namespace ShipLean.Application.Features.Usage;

// Whether a project has sprints on, for the analytics events, read through ISprintsGate and cached for 30 seconds: the setting can
// change, and the cache keeps many events a second from being one query each. A read that fails gives null, so the event goes without
// the property; that answer is cached too, so a database in trouble is not asked once per event. At most 1000 projects are held.
[RegisterSingleton]
public sealed class SprintsSettingLookup(ISprintsGate sprints, TimeProvider time, ILogger<SprintsSettingLookup> logger)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    private readonly LookupCache<Guid, bool?> _cache = new(time, Lifetime, 1000);

    // fresh: read past the cache, for an event that records a change of the setting. What is read replaces the cached value.
    public async Task<bool?> FindAsync(Guid projectId, bool fresh, CancellationToken cancellationToken)
    {
        if (!fresh && _cache.TryGet(projectId, out var cached))
        {
            return cached;
        }
        bool? enabled = null;
        try
        {
            enabled = await sprints.IsEnabledAsync(projectId, cancellationToken);
        }
        catch (Exception problem) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(problem, "Reading the sprints setting of project {ProjectId} for analytics failed", projectId);
        }
        _cache.Set(projectId, enabled);
        return enabled;
    }
}
