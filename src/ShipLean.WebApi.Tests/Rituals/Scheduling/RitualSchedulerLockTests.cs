using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.Rituals.Runs;
using ShipLean.Application.Features.Rituals.Scheduling;
using ShipLean.Contracts.Cron;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Logging;
using ShipLean.TestSupport.Rituals;

namespace ShipLean.WebApi.Tests.Rituals.Scheduling;

// SKIP LOCKED: another node holds the row lock of the earliest due ritual, and a pass must go past it to the next one instead of
// waiting. With a plain FOR UPDATE the pass waits for the lock and the time limit on the test's side cancels it.
[TestFixture]
public class RitualSchedulerLockTests : ApiFixture
{
    private static readonly TimeSpan PassLimit = TimeSpan.FromSeconds(5);

    [Test]
    public async Task Tick_WhenTheEarliestDueRitualIsLockedByAnotherNode_ShouldStartTheNextOneWithoutWaiting()
    {
        var starter = new FakeRitualRunStarter { ProjectId = SeedIds.Projects.Ship };
        using var logs = new RecordedLogs();
        var scheduler = new RitualScheduler(
            Host.Services.GetRequiredService<NpgsqlDataSource>(), starter, Host.Services.GetRequiredService<ICronSchedule>(), logs.CreateLogger<RitualScheduler>());
        var earlier = Minute(TimeSpan.FromMinutes(20));
        var later = Minute(TimeSpan.FromMinutes(10));
        await using var holder = await OpenDatabaseAsync();
        var locked = await new RitualSeeds(SeedIds.Projects.Ship).WithCron($"{earlier.Minute} * * * *").WithNextDueAt(earlier).InsertAsync(holder);
        var free = await new RitualSeeds(SeedIds.Projects.Ship).WithCron($"{later.Minute} * * * *").WithNextDueAt(later).InsertAsync(holder);

        RitualTickResult whileLocked;
        DateTimeOffset? lockedDueWhileLocked;
        await using (var transaction = await holder.BeginTransactionAsync())
        {
            try
            {
                await holder.ExecuteAsync("SELECT id FROM ritual WHERE id = @locked FOR UPDATE", new { locked }, transaction);
                using var limit = new CancellationTokenSource(PassLimit);
                whileLocked = await scheduler.TickAsync(limit.Token);
                lockedDueWhileLocked = await holder.QuerySingleAsync<DateTimeOffset?>("SELECT next_due_at FROM ritual WHERE id = @locked", new { locked }, transaction);
            }
            finally
            {
                await transaction.RollbackAsync();
            }
        }

        starter.Calls.Where(c => c.Method == nameof(IRitualRunStarter.StartAsync)).Select(c => ((RitualRunRequest)c.Arguments[0]!).RitualId).ShouldBe([free]);
        lockedDueWhileLocked.ShouldBe(earlier);
        (whileLocked.Claimed, whileLocked.Failed).ShouldBe((1, 0));

        var afterRelease = await scheduler.TickAsync(CancellationToken.None);

        starter.Calls.Count(c => c.Method == nameof(IRitualRunStarter.StartAsync) && ((RitualRunRequest)c.Arguments[0]!).RitualId == locked).ShouldBe(1);
        (afterRelease.Claimed, afterRelease.Failed).ShouldBe((1, 0));
    }

    private static DateTimeOffset Minute(TimeSpan ago)
    {
        var at = (TimeProvider.System.GetUtcNow() - ago).ToUniversalTime();
        return new DateTimeOffset(at.Year, at.Month, at.Day, at.Hour, at.Minute, 0, TimeSpan.Zero);
    }
}
