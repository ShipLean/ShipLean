using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.Rituals.Runs;
using ShipLean.Application.Features.Rituals.Scheduling;
using ShipLean.Contracts.Cron;
using ShipLean.Contracts.Rituals;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Logging;
using ShipLean.TestSupport.Rituals;

namespace ShipLean.WebApi.Tests.Rituals.Scheduling;

// RitualScheduler.TickAsync over the real table and a fake run starter. Due times are set from the real clock (the scheduler reads the
// database's), a few minutes or hours back, so each case sits well inside or outside its late-start limit. An hourly ritual's limit is
// 30 minutes, a weekly one's is 6 hours.
[TestFixture]
public class RitualSchedulerTests : ApiFixture
{
    private FakeRitualRunStarter _starter = null!;
    private RecordedLogs _logs = null!;

    [SetUp]
    public void ArrangeScheduler()
    {
        _starter = new FakeRitualRunStarter { ProjectId = SeedIds.Projects.Ship };
        _logs = new RecordedLogs();
    }

    [TearDown]
    public void DisposeLogs() => _logs.Dispose();

    private RitualScheduler Scheduler()
        => new(Host.Services.GetRequiredService<NpgsqlDataSource>(), _starter, Host.Services.GetRequiredService<ICronSchedule>(), _logs.CreateLogger<RitualScheduler>());

    private static DateTimeOffset Ago(TimeSpan span)
    {
        var at = (TimeProvider.System.GetUtcNow() - span).ToUniversalTime();
        return new DateTimeOffset(at.Year, at.Month, at.Day, at.Hour, at.Minute, 0, TimeSpan.Zero);
    }

    private static string Hourly(DateTimeOffset at) => $"{at.Minute} * * * *";

    private static string Weekly(DateTimeOffset at) => $"{at.Minute} {at.Hour} * * {(int)at.DayOfWeek}";

    private async Task<Guid> RitualAsync(string cron, DateTimeOffset dueAt, bool enabled = true)
    {
        await using var connection = await OpenDatabaseAsync();
        return await new RitualSeeds(SeedIds.Projects.Ship).WithCron(cron).WithEnabled(enabled).WithNextDueAt(dueAt).InsertAsync(connection);
    }

    private async Task<DateTimeOffset?> NextDueAsync(Guid ritualId)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<DateTimeOffset?>("SELECT next_due_at FROM ritual WHERE id = @ritualId", new { ritualId });
    }

    private IReadOnlyList<RitualFakeCall> CallsFor(Guid ritualId, string method)
        => [.. _starter.Calls.Where(c => c.Method == method && c.Arguments[0] switch
        {
            RitualRunRequest request => request.RitualId == ritualId,
            RitualMissedRuns missed => missed.RitualId == ritualId,
            _ => false,
        })];

    [Test]
    public async Task Tick_WhenRitualIsDue_ShouldStartItOnceAndMoveItOn()
    {
        var due = Ago(TimeSpan.FromMinutes(10));
        var ritual = await RitualAsync(Hourly(due), due);

        var first = await Scheduler().TickAsync(CancellationToken.None);
        var second = await Scheduler().TickAsync(CancellationToken.None);

        var starts = CallsFor(ritual, nameof(IRitualRunStarter.StartAsync));
        starts.Count.ShouldBe(1);
        starts[0].Arguments[0].ShouldBe(new RitualRunRequest(ritual, RitualRunTrigger.Schedule, due, null));
        (await NextDueAsync(ritual)).ShouldBe(due.AddHours(1));
        _starter.Published.Count(p => p.RitualId == ritual).ShouldBe(1);
        (first.Claimed, first.Failed, second.Claimed).ShouldBe((1, 0, 0));
    }

    [Test]
    public async Task Tick_WhenRitualIsNotDueOrSwitchedOff_ShouldStartNothing()
    {
        var later = await RitualAsync("0 * * * *", TimeProvider.System.GetUtcNow().AddHours(1));
        var off = await RitualAsync("0 * * * *", Ago(TimeSpan.FromMinutes(10)), enabled: false);

        await Scheduler().TickAsync(CancellationToken.None);

        _starter.Calls.Where(c => c.Arguments[0] is RitualRunRequest or RitualMissedRuns).ShouldBeEmpty();
        (await NextDueAsync(later)).ShouldNotBeNull();
        (await NextDueAsync(off)).ShouldBeNull();
    }

    [Test]
    public async Task Tick_WhenWeeklyRitualIsFiveHoursLate_ShouldStartItWithoutAMissedRun()
    {
        var due = Ago(TimeSpan.FromHours(5));
        var ritual = await RitualAsync(Weekly(due), due);

        await Scheduler().TickAsync(CancellationToken.None);

        CallsFor(ritual, nameof(IRitualRunStarter.StartAsync)).Count.ShouldBe(1);
        CallsFor(ritual, nameof(IRitualRunStarter.RecordMissedAsync)).ShouldBeEmpty();
        (await NextDueAsync(ritual)).ShouldBe(due.AddDays(7));
    }

    [Test]
    public async Task Tick_WhenThreeHourlyTimesPassedAndTheNewestIsInsideTheLimit_ShouldStartOneAndRecordTwoMissed()
    {
        var newest = Ago(TimeSpan.FromMinutes(10));
        var ritual = await RitualAsync(Hourly(newest), newest.AddHours(-2));

        await Scheduler().TickAsync(CancellationToken.None);

        var calls = _starter.Calls.Where(c => (c.Arguments[0] as RitualRunRequest)?.RitualId == ritual || (c.Arguments[0] as RitualMissedRuns)?.RitualId == ritual).ToList();
        calls.Select(c => c.Method).ShouldBe([nameof(IRitualRunStarter.StartAsync), nameof(IRitualRunStarter.RecordMissedAsync)]);
        calls[0].Arguments[0].ShouldBe(new RitualRunRequest(ritual, RitualRunTrigger.Schedule, newest, null));
        calls[1].Arguments[0].ShouldBe(new RitualMissedRuns(ritual, newest.AddHours(-1), 2, TimeSpan.FromMinutes(30)));
        (await NextDueAsync(ritual)).ShouldBe(newest.AddHours(1));
    }

    [Test]
    public async Task Tick_WhenTheNewestHourlyTimeIsOutsideTheLimit_ShouldRecordOneMissedRunAndStartNothing()
    {
        var due = Ago(TimeSpan.FromMinutes(40));
        var ritual = await RitualAsync(Hourly(due), due);

        await Scheduler().TickAsync(CancellationToken.None);

        CallsFor(ritual, nameof(IRitualRunStarter.StartAsync)).ShouldBeEmpty();
        var missed = CallsFor(ritual, nameof(IRitualRunStarter.RecordMissedAsync));
        missed.Count.ShouldBe(1);
        missed[0].Arguments[0].ShouldBe(new RitualMissedRuns(ritual, due, 1, TimeSpan.FromMinutes(30)));
        (await NextDueAsync(ritual)).ShouldBe(due.AddHours(1));
    }

    [Test]
    public async Task Tick_WhenSeveralTimesPassedAndAllAreOutsideTheLimit_ShouldRecordOneMissedRunForAll()
    {
        var newest = Ago(TimeSpan.FromMinutes(40));
        var ritual = await RitualAsync(Hourly(newest), newest.AddHours(-2));

        await Scheduler().TickAsync(CancellationToken.None);

        CallsFor(ritual, nameof(IRitualRunStarter.StartAsync)).ShouldBeEmpty();
        var missed = CallsFor(ritual, nameof(IRitualRunStarter.RecordMissedAsync));
        missed.Count.ShouldBe(1);
        missed[0].Arguments[0].ShouldBe(new RitualMissedRuns(ritual, newest, 3, TimeSpan.FromMinutes(30)));
    }

    [Test]
    public async Task Tick_WhenWeeklyRitualIsSevenHoursLate_ShouldUseTheSixHourLimit()
    {
        var due = Ago(TimeSpan.FromHours(7));
        var ritual = await RitualAsync(Weekly(due), due);

        await Scheduler().TickAsync(CancellationToken.None);

        CallsFor(ritual, nameof(IRitualRunStarter.StartAsync)).ShouldBeEmpty();
        CallsFor(ritual, nameof(IRitualRunStarter.RecordMissedAsync))[0].Arguments[0].ShouldBe(new RitualMissedRuns(ritual, due, 1, TimeSpan.FromHours(6)));
    }

    [Test]
    public async Task Tick_WhenACronCannotBeRead_ShouldLogItAndStillStartTheOthers()
    {
        var due = Ago(TimeSpan.FromMinutes(10));
        var broken = await RitualAsync("not a cron", due);
        var good = await RitualAsync(Hourly(due), due);

        var result = await Scheduler().TickAsync(CancellationToken.None);

        CallsFor(good, nameof(IRitualRunStarter.StartAsync)).Count.ShouldBe(1);
        CallsFor(broken, nameof(IRitualRunStarter.StartAsync)).ShouldBeEmpty();
        (await NextDueAsync(broken)).ShouldBe(due);
        (result.Claimed, result.Failed).ShouldBe((1, 1));
        _logs.Events.Count(e => e.Contains(broken.ToString(), StringComparison.Ordinal)).ShouldBe(1);
        await SwitchOffAsync(broken);
    }

    [Test]
    public async Task Tick_WhenTheStarterFailsForOneRitual_ShouldLeaveItDueOnceAndStartTheOthers()
    {
        var due = Ago(TimeSpan.FromMinutes(10));
        var failing = await RitualAsync(Hourly(due), due);
        var good = await RitualAsync(Hourly(due), due);
        var inner = _starter.OnStart;
        _starter.OnStart = request => request.RitualId == failing ? throw new InvalidOperationException("The run could not be written.") : inner(request);

        var result = await Scheduler().TickAsync(CancellationToken.None);

        CallsFor(failing, nameof(IRitualRunStarter.StartAsync)).Count.ShouldBe(1);
        CallsFor(good, nameof(IRitualRunStarter.StartAsync)).Count.ShouldBe(1);
        (await NextDueAsync(failing)).ShouldBe(due);
        (await NextDueAsync(good)).ShouldBe(due.AddHours(1));
        result.Failed.ShouldBe(1);
        await SwitchOffAsync(failing);
    }

    [Test]
    public async Task Tick_WhenTheStarterIsCancelledByATimeoutForOneRitual_ShouldLeaveItDueAndStartTheOthers()
    {
        var due = Ago(TimeSpan.FromMinutes(10));
        var timedOut = await RitualAsync(Hourly(due), due);
        var good = await RitualAsync(Hourly(due), due);
        var inner = _starter.OnStart;
        _starter.OnStart = request => request.RitualId == timedOut ? throw new TaskCanceledException("The start timed out.") : inner(request);

        var result = await Scheduler().TickAsync(CancellationToken.None);

        CallsFor(good, nameof(IRitualRunStarter.StartAsync)).Count.ShouldBe(1);
        (await NextDueAsync(timedOut)).ShouldBe(due);
        result.Failed.ShouldBe(1);
        await SwitchOffAsync(timedOut);
    }

    private async Task SwitchOffAsync(Guid ritualId)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE ritual SET enabled = false, next_due_at = NULL WHERE id = @ritualId", new { ritualId });
    }
}
