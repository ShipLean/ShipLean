using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ShipLean.Application.Features.Analytics.Umami;
using ShipLean.Application.Features.Usage;
using ShipLean.Contracts.Analytics;
using ShipLean.Contracts.Sprints;

namespace ShipLean.UnitTest.Usage;

// The cache in front of the sprints setting, with a gate that counts its reads and a clock the test moves.
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class SprintsSettingLookupTests
{
    private static readonly Guid ProjectId = Guid.Parse("66666666-2222-3333-4444-555555555555");

    private sealed class CountingGate : ISprintsGate
    {
        public bool Enabled { get; set; } = true;

        public Exception? Failure { get; set; }

        public int Reads { get; private set; }

        public Task RequireEnabledAsync(Guid projectId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> IsEnabledAsync(Guid projectId, CancellationToken cancellationToken = default)
        {
            Reads++;
            return Failure is null ? Task.FromResult(Enabled) : Task.FromException<bool>(Failure);
        }
    }

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.Zero));
    private readonly CountingGate _gate = new();

    private SprintsSettingLookup Lookup() => new(_gate, _clock, NullLogger<SprintsSettingLookup>.Instance);

    [Test]
    public async Task Find_WhenAskedAgainWithin30Seconds_ShouldNotReadAgain()
    {
        var lookup = Lookup();
        await lookup.FindAsync(ProjectId, fresh: false, CancellationToken.None);
        _gate.Enabled = false;
        _clock.Advance(TimeSpan.FromSeconds(29));

        var found = await lookup.FindAsync(ProjectId, fresh: false, CancellationToken.None);

        found.ShouldBe(true);
        _gate.Reads.ShouldBe(1);
    }

    [Test]
    public async Task Find_When30SecondsHavePassed_ShouldReadAgain()
    {
        var lookup = Lookup();
        await lookup.FindAsync(ProjectId, fresh: false, CancellationToken.None);
        _gate.Enabled = false;
        _clock.Advance(TimeSpan.FromSeconds(30));

        var found = await lookup.FindAsync(ProjectId, fresh: false, CancellationToken.None);

        found.ShouldBe(false);
    }

    [Test]
    public async Task Find_WhenFresh_ShouldReadPastTheCacheAndReplaceIt()
    {
        var lookup = Lookup();
        await lookup.FindAsync(ProjectId, fresh: false, CancellationToken.None);
        _gate.Enabled = false;

        var fresh = await lookup.FindAsync(ProjectId, fresh: true, CancellationToken.None);
        var next = await lookup.FindAsync(ProjectId, fresh: false, CancellationToken.None);

        fresh.ShouldBe(false);
        next.ShouldBe(false);
        _gate.Reads.ShouldBe(2);
    }

    [Test]
    public async Task Find_WhenTheReadFails_ShouldGiveNothingAndNotAskAgainFor30Seconds()
    {
        var lookup = Lookup();
        _gate.Failure = new TimeoutException("down");

        var first = await lookup.FindAsync(ProjectId, fresh: false, CancellationToken.None);
        var second = await lookup.FindAsync(ProjectId, fresh: false, CancellationToken.None);

        first.ShouldBeNull();
        second.ShouldBeNull();
        _gate.Reads.ShouldBe(1);
    }

    [Test]
    public async Task Find_WhenCancelled_ShouldThrow()
    {
        _gate.Failure = new OperationCanceledException();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => Lookup().FindAsync(ProjectId, fresh: false, cancelled.Token));
    }

    [Test]
    public void UmamiData_WhenTrimmed_ShouldKeepSprintsEnabled()
    {
        var properties = Enumerable.Range(0, UmamiPayload.MaxProperties).ToDictionary(i => $"extra_{i}", i => (object)(long)i);
        properties[AnalyticsProps.SprintsEnabled] = false;

        var data = UmamiPayload.Data(properties);

        data[AnalyticsProps.SprintsEnabled].ShouldBe(false);
    }
}
