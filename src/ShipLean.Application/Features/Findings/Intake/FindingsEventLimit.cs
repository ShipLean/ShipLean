using System.Threading.RateLimiting;

namespace ShipLean.Application.Features.Findings.Intake;

// The events each project may add in a minute (K2), counted in this process by ASP.NET Core's fixed window limiter with
// an event as a permit. A window is timed by TimeProvider, not by the limiter's own timer: a minute after a project's
// window began, its next batch begins another. One window is kept for each project that has sent.
internal sealed class FindingsEventLimit(TimeProvider clock, int events) : IDisposable
{
    private static readonly TimeSpan Length = TimeSpan.FromMinutes(1);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, (long Began, FixedWindowRateLimiter Limiter)> _windows = [];

    // False takes nothing: the project's minute has no room for this many.
    public bool TryTake(Guid projectId, int count)
    {
        lock (_gate)
        {
            if (!_windows.TryGetValue(projectId, out var window) || clock.GetElapsedTime(window.Began) >= Length)
            {
                window.Limiter?.Dispose();
                window = (clock.GetTimestamp(), new FixedWindowRateLimiter(
                    new FixedWindowRateLimiterOptions { PermitLimit = events, Window = Length, QueueLimit = 0, AutoReplenishment = false }));
                _windows[projectId] = window;
            }

            using var lease = window.Limiter.AttemptAcquire(count);
            return lease.IsAcquired;
        }
    }

    public void Dispose()
    {
        foreach (var window in _windows.Values)
        {
            window.Limiter.Dispose();
        }
    }
}
