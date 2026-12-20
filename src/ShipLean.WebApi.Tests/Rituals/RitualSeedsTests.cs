using Dapper;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Rituals;

// The seeds for wave 1's tests: a ritual and a run in every state the table allows, and a ritual session in every session state.
[TestFixture]
public class RitualSeedsTests : ApiFixture
{
    [Test]
    public async Task Ritual_WhenOnOrOff_ShouldHaveADueTimeExactlyWhenOn()
    {
        await using var connection = await OpenDatabaseAsync();

        var on = await new RitualSeeds(SeedIds.Projects.Ship).InsertAsync(connection);
        var off = await new RitualSeeds(SeedIds.Projects.Ship).WithEnabled(false).InsertAsync(connection);

        var due = (await connection.QueryAsync<(Guid Id, bool HasDue)>("SELECT id, next_due_at IS NOT NULL FROM ritual WHERE id IN (@on, @off)", new { on, off })).ToDictionary(r => r.Id, r => r.HasDue);
        (due[on], due[off]).ShouldBe((true, false));
    }

    [TestCase("skipped", "stillRunning")]
    [TestCase("skipped", "waitingForAnswer")]
    [TestCase("skipped", "missed")]
    [TestCase("blocked", "noConnection")]
    [TestCase("blocked", "noRepository")]
    [TestCase("blocked", "ritualsOff")]
    [TestCase("blocked", "actorLeft")]
    public async Task Run_WhenNotStarted_ShouldBeInsertedWithItsReason(string outcome, string reason)
    {
        await using var connection = await OpenDatabaseAsync();
        var ritual = await new RitualSeeds(SeedIds.Projects.Ship).InsertAsync(connection);

        var run = await RitualSeeds.InsertRunAsync(connection, ritual, outcome, reason);

        (await connection.QuerySingleAsync<(string Outcome, string Reason)>("SELECT outcome, reason FROM ritual_run WHERE id = @run", new { run })).ShouldBe((outcome, reason));
    }

    [Test]
    public async Task Run_WhenManualAndSeen_ShouldBeInsertedWithItsPerson()
    {
        await using var connection = await OpenDatabaseAsync();
        var ritual = await new RitualSeeds(SeedIds.Projects.Ship).InsertAsync(connection);

        var run = await RitualSeeds.InsertRunAsync(connection, ritual, trigger: "manual", seenAt: TimeProvider.System.GetUtcNow(), seenBy: SeedIds.Users.Priya);

        var row = await connection.QuerySingleAsync<(Guid? StartedBy, bool Scheduled, Guid? SeenBy)>(
            "SELECT started_by, scheduled_for IS NOT NULL, seen_by FROM ritual_run WHERE id = @run", new { run });
        row.ShouldBe((SeedIds.Users.Joel, false, SeedIds.Users.Priya));
    }

    [TestCase("submitted")]
    [TestCase("working")]
    [TestCase("inputRequired")]
    [TestCase("completed")]
    [TestCase("failed")]
    [TestCase("canceled")]
    [TestCase("stale")]
    public async Task StartedRun_WhenSessionInAState_ShouldBeInsertedWithARitualSession(string state)
    {
        await using var connection = await OpenDatabaseAsync();
        var ritual = await new RitualSeeds(SeedIds.Projects.Ship).InsertAsync(connection);
        var relay = await AgentSessionSeeds.InsertConnectionAsync(connection);

        var (run, session) = await RitualSeeds.InsertStartedRunAsync(connection, ritual, relay, state);

        var row = await connection.QuerySingleAsync<(string Mode, Guid? WorkItem, Guid? Ritual, string State, Guid? RunSession)>(
            "SELECT s.mode, s.work_item_id, s.ritual_id, s.state, r.agent_session_id FROM agent_session s JOIN ritual_run r ON r.agent_session_id = s.id WHERE r.id = @run", new { run });
        row.ShouldBe(("ritual", null, ritual, state, session));
    }
}
