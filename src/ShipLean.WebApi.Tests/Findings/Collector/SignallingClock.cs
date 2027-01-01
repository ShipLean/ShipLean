using Microsoft.Extensions.Time.Testing;

namespace ShipLean.WebApi.Tests.Findings.Collector;

// A fake clock that says when someone starts waiting for a given time, so a test moves it only after that.
internal sealed class SignallingClock() : FakeTimeProvider(System.GetUtcNow())
{
    private TimeSpan _expected;
    private TaskCompletionSource _started = new();

    public Task ExpectTimer(TimeSpan dueTime, CancellationToken giveUp)
    {
        _expected = dueTime;
        var started = _started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        giveUp.Register(() => started.TrySetCanceled(giveUp));
        return _started.Task;
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        if (dueTime == _expected)
        {
            _started.TrySetResult();
        }

        return timer;
    }
}
