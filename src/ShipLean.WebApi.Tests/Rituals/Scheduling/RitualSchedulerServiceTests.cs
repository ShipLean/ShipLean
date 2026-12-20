using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Application.Features.Rituals.Scheduling;
using ShipLean.WebApi.Tests.Import.Jira;

namespace ShipLean.WebApi.Tests.Rituals.Scheduling;

// The 15 second loop (D9) on a fake clock, with a scheduler whose pass the test scripts. The loop makes its wait before each pass, so once a pass
// has started its timer exists and one Advance is enough. A pass that fails for any reason except the host stopping is logged and tried again
// after the wait: an exception out of a BackgroundService stops the host.
[TestFixture]
[CancelAfter(30000)]
public class RitualSchedulerServiceTests
{
    private FakeTimeProvider _clock = null!;
    private RecordingLogger<RitualSchedulerService> _logger = null!;
    private PassScript _script = null!;
    private RitualSchedulerService _service = null!;

    [SetUp]
    public void Arrange()
    {
        _clock = new FakeTimeProvider();
        _logger = new RecordingLogger<RitualSchedulerService>();
        _script = new PassScript();
        _service = new RitualSchedulerService(new ScriptedScopes(_script), _clock, _logger);
    }

    [TearDown]
    public async Task StopTheLoop()
    {
        await _service.StopAsync(CancellationToken.None);
        _service.Dispose();
    }

    private int Errors => _logger.Entries.Count(e => e.Level == LogLevel.Error);

    // The loop ended, or the pass it was waiting for started: whichever comes first, so a loop that died fails here and doesn't hang.
    private async Task<bool> PassStartedAsync(int pass)
    {
        var started = _script.StartedAsync(pass);
        await Task.WhenAny(started, _service.ExecuteTask!);
        return started.IsCompleted;
    }

    [Test]
    public async Task Pass_WhenItThrows_ShouldBeLoggedOnceAndTriedAgainAfterTheWait()
    {
        _script.Behave(1, _ => throw new InvalidOperationException("The database went away."));
        await _service.StartAsync(CancellationToken.None);
        await _script.StartedAsync(1);

        _clock.Advance(RitualSchedulerService.Every);

        (await PassStartedAsync(2)).ShouldBeTrue();
        Errors.ShouldBe(1);
    }

    [Test]
    public async Task Pass_WhenItIsCancelledByATimeoutWhileTheHostIsNotStopping_ShouldBeLoggedOnceAndTriedAgainAfterTheWait()
    {
        _script.Behave(1, _ => throw new TaskCanceledException("The pass timed out."));
        await _service.StartAsync(CancellationToken.None);
        await _script.StartedAsync(1);

        _clock.Advance(RitualSchedulerService.Every);

        (await PassStartedAsync(2)).ShouldBeTrue();
        Errors.ShouldBe(1);
    }

    [Test]
    public async Task Stop_DuringTheWait_ShouldEndTheLoopWithoutAnErrorOrAnErrorLog()
    {
        await _service.StartAsync(CancellationToken.None);
        await _script.EndedAsync(1);

        await _service.StopAsync(CancellationToken.None);

        (_service.ExecuteTask!.Status, Errors).ShouldBe((TaskStatus.RanToCompletion, 0));
    }

    [Test]
    public async Task Stop_DuringAPass_ShouldEndTheLoopWithoutAnErrorOrAnErrorLog()
    {
        _script.Behave(1, token => Task.Delay(Timeout.Infinite, token));
        await _service.StartAsync(CancellationToken.None);
        await _script.StartedAsync(1);

        await _service.StopAsync(CancellationToken.None);

        (_service.ExecuteTask!.Status, Errors).ShouldBe((TaskStatus.RanToCompletion, 0));
    }

    [Test]
    public async Task Pass_WhenItTakesLongerThanTheWait_ShouldNotOverlapTheNextOne()
    {
        var release = new TaskCompletionSource();
        _script.Behave(1, _ => release.Task);
        await _service.StartAsync(CancellationToken.None);
        await _script.StartedAsync(1);

        _clock.Advance(RitualSchedulerService.Every * 2);
        release.SetResult();

        (await PassStartedAsync(2)).ShouldBeTrue();
        _script.MostRunningAtOnce.ShouldBe(1);
    }

    [Test]
    public async Task Clock_WhenItJumpsFarAhead_ShouldGiveOneNextPassAndNotOneForEveryPeriodSkipped()
    {
        var release = new TaskCompletionSource();
        _script.Behave(2, _ => release.Task);
        _script.Behave(3, token => Task.Delay(Timeout.Infinite, token));
        await _service.StartAsync(CancellationToken.None);
        await _script.StartedAsync(1);

        _clock.Advance(TimeSpan.FromHours(1));
        (await PassStartedAsync(2)).ShouldBeTrue();
        release.SetResult();
        _clock.Advance(RitualSchedulerService.Every);
        (await PassStartedAsync(3)).ShouldBeTrue();

        _script.Passes.ShouldBe(3);
    }

    // A pass the test scripts: by default it ends at once. Its signals say that pass n has started or ended.
    private sealed class PassScript
    {
        private readonly ConcurrentDictionary<int, Func<CancellationToken, Task>> _behaviours = new();
        private readonly ConcurrentDictionary<int, TaskCompletionSource> _started = new();
        private readonly ConcurrentDictionary<int, TaskCompletionSource> _ended = new();
        private readonly object _gate = new();
        private int _running;
        private int _most;
        private int _passes;

        public int Passes => Volatile.Read(ref _passes);

        public int MostRunningAtOnce
        {
            get
            {
                lock (_gate)
                {
                    return _most;
                }
            }
        }

        public void Behave(int pass, Func<CancellationToken, Task> behaviour) => _behaviours[pass] = behaviour;

        public Task StartedAsync(int pass) => Signal(_started, pass).Task;

        public Task EndedAsync(int pass) => Signal(_ended, pass).Task;

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            var pass = Interlocked.Increment(ref _passes);
            var running = Interlocked.Increment(ref _running);
            NoteRunning(running);
            Signal(_started, pass).TrySetResult();
            try
            {
                if (_behaviours.TryGetValue(pass, out var behaviour))
                {
                    await behaviour(cancellationToken);
                }
            }
            finally
            {
                Interlocked.Decrement(ref _running);
                Signal(_ended, pass).TrySetResult();
            }
        }

        private static TaskCompletionSource Signal(ConcurrentDictionary<int, TaskCompletionSource> signals, int pass)
            => signals.GetOrAdd(pass, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

        private void NoteRunning(int running)
        {
            lock (_gate)
            {
                _most = Math.Max(_most, running);
            }
        }
    }

    // A scope that answers the scheduler with the scripted one and nothing else.
    private sealed class ScriptedScopes(PassScript script) : IServiceScopeFactory, IServiceScope, IServiceProvider
    {
        public IServiceProvider ServiceProvider => this;

        public IServiceScope CreateScope() => this;

        public object? GetService(Type serviceType) => serviceType == typeof(RitualScheduler) ? new ScriptedScheduler(script) : null;

        public void Dispose()
        {
        }
    }

    // The loop resolves the scheduler from a scope and calls TickAsync; the constructor's services are never used.
    private sealed class ScriptedScheduler(PassScript script)
        : RitualScheduler(NpgsqlDataSource.Create("Host=localhost"), null!, null!, NullLogger<RitualScheduler>.Instance)
    {
        public override async Task<RitualTickResult> TickAsync(CancellationToken cancellationToken)
        {
            await script.RunAsync(cancellationToken);
            return new RitualTickResult(0, 0);
        }
    }
}
