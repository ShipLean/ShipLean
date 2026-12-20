using Npgsql;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Rituals.Views;

// The mark on the menu item counts rituals, not runs: a ritual counts while a run of it waits for an answer, or while a failed, stale or
// blocked run of it has not been opened. A member's answer is always 0.
[TestFixture]
public class RitualMarkTests : RitualViewsFixture
{
    private static readonly DateTimeOffset At = new(2026, 3, 2, 19, 0, 0, TimeSpan.Zero);

    private async Task<int> MarkAfterAsync(Func<NpgsqlConnection, Arranged, Guid, Task> arrange, TestUser? reader = null)
    {
        var project = await ArrangeAsync();
        await using (var connection = await OpenDatabaseAsync())
        {
            var ritual = await RitualAsync(connection, project.ProjectId);
            await arrange(connection, project, ritual);
        }

        return (await GetAsync(Url(project.ProjectId, "/mark"), reader is null ? null : Api.ActingAs(reader)))["count"]!.GetValue<int>();
    }

    [TestCase("failed")]
    [TestCase("stale")]
    public async Task Mark_WhenARunFailedOrWentStaleAndNobodyOpenedIt_ShouldCountTheRitual(string state)
    {
        var count = await MarkAfterAsync(async (c, p, r) => await RitualSeeds.InsertStartedRunAsync(c, r, p.ConnectionId, state, createdAt: At));

        count.ShouldBe(1);
    }

    [Test]
    public async Task Mark_WhenABlockedRunWasNotOpened_ShouldCountTheRitual()
    {
        var count = await MarkAfterAsync(async (c, _, r) => await RitualSeeds.InsertRunAsync(c, r, "blocked", "noConnection", createdAt: At));

        count.ShouldBe(1);
    }

    [TestCase("failed")]
    [TestCase("stale")]
    public async Task Mark_WhenAFailedRunWasOpened_ShouldNotCountTheRitual(string state)
    {
        var count = await MarkAfterAsync(async (c, p, r) => await RitualSeeds.InsertStartedRunAsync(c, r, p.ConnectionId, state, createdAt: At, seenAt: At.AddHours(1), seenBy: SeedIds.Users.Joel));

        count.ShouldBe(0);
    }

    [Test]
    public async Task Mark_WhenARunWaitsForAnAnswerEvenIfSeen_ShouldCountTheRitual()
    {
        var count = await MarkAfterAsync(async (c, p, r) => await RitualSeeds.InsertStartedRunAsync(c, r, p.ConnectionId, "inputRequired", createdAt: At, seenAt: At.AddHours(1), seenBy: SeedIds.Users.Joel));

        count.ShouldBe(1);
    }

    [TestCase("stillRunning")]
    [TestCase("waitingForAnswer")]
    [TestCase("missed")]
    public async Task Mark_WhenARunWasSkipped_ShouldNeverCountTheRitual(string reason)
    {
        var count = await MarkAfterAsync(async (c, _, r) => await RitualSeeds.InsertRunAsync(c, r, "skipped", reason, createdAt: At));

        count.ShouldBe(0);
    }

    [TestCase("working")]
    [TestCase("submitted")]
    [TestCase("completed")]
    [TestCase("canceled")]
    public async Task Mark_WhenARunIsNotFailedOrWaiting_ShouldNotCountTheRitual(string state)
    {
        var count = await MarkAfterAsync(async (c, p, r) => await RitualSeeds.InsertStartedRunAsync(c, r, p.ConnectionId, state, createdAt: At));

        count.ShouldBe(0);
    }

    [Test]
    public async Task Mark_WhenARitualHasTwoFailuresAndAWaitingRun_ShouldCountItOnce()
    {
        var count = await MarkAfterAsync(async (c, p, r) =>
        {
            await RitualSeeds.InsertStartedRunAsync(c, r, p.ConnectionId, "failed", createdAt: At);
            await RitualSeeds.InsertStartedRunAsync(c, r, p.ConnectionId, "failed", createdAt: At.AddHours(1));
            await RitualSeeds.InsertRunAsync(c, r, "blocked", "noRepository", createdAt: At.AddHours(2));
            await RitualSeeds.InsertStartedRunAsync(c, r, p.ConnectionId, "inputRequired", createdAt: At.AddHours(3));
        });

        count.ShouldBe(1);
    }

    [Test]
    public async Task Mark_WhenSeveralRitualsNeedAttention_ShouldCountEachOnce()
    {
        var count = await MarkAfterAsync(async (c, p, first) =>
        {
            await RitualSeeds.InsertStartedRunAsync(c, first, p.ConnectionId, "failed", createdAt: At);
            var second = await RitualAsync(c, p.ProjectId, "Second");
            await RitualSeeds.InsertStartedRunAsync(c, second, p.ConnectionId, "inputRequired", createdAt: At);
            var third = await RitualAsync(c, p.ProjectId, "Third");
            await RitualSeeds.InsertRunAsync(c, third, "skipped", "missed", createdAt: At);
        });

        count.ShouldBe(2);
    }

    [Test]
    public async Task Mark_WhenAnotherProjectNeedsAttention_ShouldNotCountIt()
    {
        var other = await ArrangeAsync();
        await using (var connection = await OpenDatabaseAsync())
        {
            var ritual = await RitualAsync(connection, other.ProjectId);
            await RitualSeeds.InsertStartedRunAsync(connection, ritual, other.ConnectionId, "failed", createdAt: At);
        }

        var count = await MarkAfterAsync((_, _, _) => Task.CompletedTask);

        count.ShouldBe(0);
    }

    [Test]
    public async Task Mark_WhenAMemberAsks_ShouldAnswerZeroWhateverFailed()
    {
        var count = await MarkAfterAsync(async (c, p, r) => await RitualSeeds.InsertStartedRunAsync(c, r, p.ConnectionId, "failed", createdAt: At), TestUser.Mei);

        count.ShouldBe(0);
    }

    [Test]
    public async Task Mark_AfterTheFailedRunIsOpened_ShouldDropToZero()
    {
        var project = await ArrangeAsync();
        Guid ritual, run;
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await RitualAsync(connection, project.ProjectId);
            (run, _) = await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, "failed", createdAt: At);
        }

        var before = (await GetAsync(Url(project.ProjectId, "/mark")))["count"]!.GetValue<int>();
        using var seen = await Api.PostJsonAsync(Url(project.ProjectId, $"/{ritual}/runs/{run}/seen"));
        var after = (await GetAsync(Url(project.ProjectId, "/mark")))["count"]!.GetValue<int>();

        ((int)seen.StatusCode, before, after).ShouldBe((204, 1, 0));
    }
}
