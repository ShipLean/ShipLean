using Dapper;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Identity;

namespace ShipLean.WebApi.Tests.Rituals.Views;

// What a run says in the list, in every state: its state on the wire and its text, with the literal wording. Joel reads in Bangkok (UTC+07:00).
[TestFixture]
public class RitualRunStateTextTests : RitualViewsFixture
{
    // 19:00 UTC on 2 March 2026, which is 02:00 on the 3rd in Bangkok.
    private static readonly DateTimeOffset Due = new(2026, 3, 2, 19, 0, 0, TimeSpan.Zero);

    public sealed record StateCase(string Name, string State, string? Reason, string Text, Func<NpgsqlConnection, Guid, Arranged, Task> Arrange)
    {
        public override string ToString() => Name;
    }

    private static Task<(Guid RunId, Guid SessionId)> StartedAsync(NpgsqlConnection c, Guid ritual, Arranged p, string state)
        => RitualSeeds.InsertStartedRunAsync(c, ritual, p.ConnectionId, state, scheduledFor: Due, createdAt: Due);

    // A run that did not start is written when a node claims it, which is after its due time for a missed one: 7 h 10 min later is 09:10 in Bangkok.
    private static Task<Guid> NotStartedAsync(NpgsqlConnection c, Guid ritual, string outcome, string reason, int? missedCount = null, int? limit = null, Guid? actsAs = null, TimeSpan? writtenAfter = null)
        => RitualSeeds.InsertRunAsync(c, ritual, outcome, reason, scheduledFor: Due, createdAt: Due + (writtenAfter ?? TimeSpan.Zero), missedCount: missedCount, lateLimitMinutes: limit, actsAs: actsAs);

    private static readonly TimeSpan Missed = TimeSpan.FromHours(7) + TimeSpan.FromMinutes(10);
    private static readonly TimeSpan TenMinutes = TimeSpan.FromMinutes(10);

    private static IEnumerable<StateCase> Cases()
    {
        yield return new("starting", "starting", null, "Waiting for {connection}", async (c, r, p) => await StartedAsync(c, r, p, "submitted"));
        yield return new("working", "working", null, "Checking 412 links on the help pages", async (c, r, p) =>
        {
            var (_, session) = await StartedAsync(c, r, p, "working");
            await AddActivityAsync(c, session, "action", null, Due.AddMinutes(1), "Opening", "the help index");
            await AddActivityAsync(c, session, "thought", "Checking 412 links on the help pages", Due.AddMinutes(2));
        });
        yield return new("working with an action", "working", null, "Opening the help index", async (c, r, p) =>
        {
            var (_, session) = await StartedAsync(c, r, p, "working");
            await AddActivityAsync(c, session, "thought", "Looking around", Due.AddMinutes(1));
            await AddActivityAsync(c, session, "action", null, Due.AddMinutes(2), "Opening", "the help index");
        });
        yield return new("needs input", "needsInput", null, "Is 3.2 released, or should I compare the docs with 3.1?", async (c, r, p) =>
        {
            var (_, session) = await StartedAsync(c, r, p, "inputRequired");
            await AddActivityAsync(c, session, "thought", "Reading the changelog", Due.AddMinutes(1));
            await AddActivityAsync(c, session, "elicitation", "Is 3.2 released, or should I compare the docs with 3.1?", Due.AddMinutes(2));
        });
        yield return new("completed", "completed", null, "Nothing is behind.", async (c, r, p) =>
        {
            var (_, session) = await StartedAsync(c, r, p, "completed");
            await AddActivityAsync(c, session, "response", "Nothing is behind.", Due.AddMinutes(5));
        });
        yield return new("completed, long message", "completed", null, "First line\nSecond line", async (c, r, p) =>
        {
            var (_, session) = await StartedAsync(c, r, p, "completed");
            await AddActivityAsync(c, session, "response", "First line\nSecond line\nThird line\nFourth line", Due.AddMinutes(5));
        });
        yield return new("failed", "failed", null, "The agent connection didn't take the job: 503 Service Unavailable.", async (c, r, p) =>
        {
            var session = await AgentSessionSeeds.ForRitual(r, p.ConnectionId).WithState("failed").WithEndReason(AgentEndReasons.DeliveryFailed).WithEndDetail("503 Service Unavailable.").WithCreatedAt(Due).InsertAsync(c);
            await AttachAsync(c, r, session);
        });
        yield return new("stale", "stale", null, "The agent went quiet for 30 minutes.", async (c, r, p) =>
        {
            var session = await AgentSessionSeeds.ForRitual(r, p.ConnectionId).WithState("stale").WithEndReason(AgentEndReasons.Stale).WithCreatedAt(Due).InsertAsync(c);
            await AttachAsync(c, r, session);
        });
        yield return new("canceled", "canceled", null, "Stopped by Priya Shah", async (c, r, p) =>
        {
            var (_, session) = await StartedAsync(c, r, p, "canceled");
            await AddStopDeliveryAsync(c, session, "Priya Shah");
        });
        yield return new("skipped, still running", "skipped", "stillRunning", "The last run was still going.", async (c, r, _) => await NotStartedAsync(c, r, "skipped", "stillRunning"));
        yield return new("skipped, still running, written 10 minutes late", "skipped", "stillRunning", "The last run was still going.", async (c, r, _) => await NotStartedAsync(c, r, "skipped", "stillRunning", writtenAfter: TenMinutes));
        yield return new("skipped, waiting", "skipped", "waitingForAnswer", "The last run was waiting for an answer.", async (c, r, _) => await NotStartedAsync(c, r, "skipped", "waitingForAnswer"));
        yield return new("skipped, missed, 6 hours", "skipped", "missed", "ShipLean was down until 09:10, past the 6-hour limit for a late start.", async (c, r, _) => await NotStartedAsync(c, r, "skipped", "missed", 1, 360, writtenAfter: Missed));
        yield return new("skipped, missed, 30 minutes", "skipped", "missed", "ShipLean was down until 09:10, past the 30-minute limit for a late start.", async (c, r, _) => await NotStartedAsync(c, r, "skipped", "missed", 1, 30, writtenAfter: Missed));
        yield return new("skipped, missed, 90 minutes", "skipped", "missed", "ShipLean was down until 09:10, past the 90-minute limit for a late start.", async (c, r, _) => await NotStartedAsync(c, r, "skipped", "missed", 1, 90, writtenAfter: Missed));
        yield return new("skipped, several missed", "skipped", "missed", "3 runs were missed while ShipLean was down.", async (c, r, _) => await NotStartedAsync(c, r, "skipped", "missed", 3, 360, writtenAfter: Missed));
        yield return new("blocked, no connection", "blocked", "noConnection", "This project has no agent connection. Choose one in the project's General settings.", async (c, r, _) => await NotStartedAsync(c, r, "blocked", "noConnection"));
        yield return new("blocked, no repository", "blocked", "noRepository", "This project has no repository. Add its URL in the project's General settings.", async (c, r, _) => await NotStartedAsync(c, r, "blocked", "noRepository"));
        yield return new("blocked, no connection, written 10 minutes late", "blocked", "noConnection", "This project has no agent connection. Choose one in the project's General settings.", async (c, r, _) => await NotStartedAsync(c, r, "blocked", "noConnection", writtenAfter: TenMinutes));
        yield return new("blocked, rituals off", "blocked", "ritualsOff", "Rituals was turned off.", async (c, r, _) => await NotStartedAsync(c, r, "blocked", "ritualsOff"));
        yield return new("blocked, actor left", "blocked", "actorLeft", "Sam Rivera left the project. Save the ritual to run it as you.", async (c, r, _) => await NotStartedAsync(c, r, "blocked", "actorLeft", actsAs: SeedIds.Users.Sam));
    }

    public static IEnumerable<TestCaseData> AllCases() => Cases().Select(c => new TestCaseData(c).SetArgDisplayNames(c.Name));

    private static Task AttachAsync(NpgsqlConnection connection, Guid ritualId, Guid sessionId)
        => connection.ExecuteAsync(
            """
            INSERT INTO ritual_run (id, ritual_id, trigger, scheduled_for, acts_as, created_at, claimed_by_host, outcome, agent_session_id)
            VALUES (@id, @ritualId, 'schedule', @due, @actsAs, @due, 'seed', 'started', @sessionId)
            """,
            new { id = Guid.CreateVersion7(), ritualId, due = Due, actsAs = SeedIds.Users.Joel, sessionId });

    [SetUp]
    public Task ReadInBangkokAsync() => ViewerZoneArrange.SetAsync(Api, TestUser.Joel, ViewerZoneTestData.BangkokId);

    private async Task<System.Text.Json.Nodes.JsonNode> OnlyRunAsync(Arranged project, Func<NpgsqlConnection, Guid, Task> arrange, ApiClient? api = null)
    {
        Guid ritual;
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await RitualAsync(connection, project.ProjectId);
            await arrange(connection, ritual);
        }

        var runs = await RunsAsync(project.ProjectId, ritual, api);
        runs.Count.ShouldBe(1);
        return runs[0]!;
    }

    [TestCaseSource(nameof(AllCases))]
    public async Task Runs_InEveryState_ShouldSayTheirStateAndTheirText(StateCase state)
    {
        var project = await ArrangeAsync();

        var run = await OnlyRunAsync(project, (c, r) => state.Arrange(c, r, project));

        (run["state"]!.GetValue<string>(), run["reason"]?.GetValue<string>(), run["text"]!.GetValue<string>(), run["startedByLabel"]!.GetValue<string>())
            .ShouldBe((state.State, state.Reason, state.Text.Replace("{connection}", project.ConnectionName, StringComparison.Ordinal), "Schedule"));
    }

    [Test]
    public async Task Runs_WhenAMemberReadsADeliveryFailure_ShouldNotShowTheDetail()
    {
        var project = await ArrangeAsync();

        var run = await OnlyRunAsync(
            project,
            async (c, r) =>
            {
                var session = await AgentSessionSeeds.ForRitual(r, project.ConnectionId).WithState("failed").WithEndReason(AgentEndReasons.DeliveryFailed).WithEndDetail("503 from https://relay.internal:8443").WithCreatedAt(Due).InsertAsync(c);
                await AttachAsync(c, r, session);
            },
            Api.ActingAs(TestUser.Mei));

        run["text"]!.GetValue<string>().ShouldBe("The agent connection didn't take the job.");
    }

    [Test]
    public async Task Runs_WhenAnAgentErrorHasSeveralLines_ShouldShowTheFirstLine()
    {
        var project = await ArrangeAsync();

        var run = await OnlyRunAsync(
            project,
            async (c, r) =>
            {
                var session = await AgentSessionSeeds.ForRitual(r, project.ConnectionId).WithState("failed").WithEndReason(AgentEndReasons.AgentError).WithEndDetail("npm ERR! code E404\nnpm ERR! more").WithCreatedAt(Due).InsertAsync(c);
                await AttachAsync(c, r, session);
            });

        run["text"]!.GetValue<string>().ShouldBe("The agent reported an error: npm ERR! code E404");
    }

    [TestCase(119, false)]
    [TestCase(120, false)]
    [TestCase(121, true)]
    public async Task Runs_WhenAScheduledRunStartedAfterItsDueTime_ShouldBeLateOnlyPastTwoMinutes(int seconds, bool late)
    {
        var project = await ArrangeAsync();

        var run = await OnlyRunAsync(
            project,
            async (c, r) =>
            {
                var (_, session) = await RitualSeeds.InsertStartedRunAsync(c, r, project.ConnectionId, "completed", scheduledFor: Due, createdAt: Due.AddSeconds(seconds));
                await AddActivityAsync(c, session, "response", "Nothing is behind.", Due.AddMinutes(5));
            });

        (run["text"]!.GetValue<string>(), run["startedByLabel"]!.GetValue<string>()).ShouldBe(
            late ? ("ShipLean was down at 02:00, so this run started late. Nothing is behind.", "Schedule, at 02:02") : ("Nothing is behind.", "Schedule"));
    }

    [Test]
    public async Task Runs_WhenALateRunIsStillWorking_ShouldKeepItsActivityTextAndSayWhenItStarted()
    {
        var project = await ArrangeAsync();

        var run = await OnlyRunAsync(
            project,
            async (c, r) =>
            {
                var (_, session) = await RitualSeeds.InsertStartedRunAsync(c, r, project.ConnectionId, "working", scheduledFor: Due, createdAt: Due.AddHours(3));
                await AddActivityAsync(c, session, "thought", "Reading the lockfile", Due.AddHours(3));
            });

        (run["text"]!.GetValue<string>(), run["startedByLabel"]!.GetValue<string>()).ShouldBe(("Reading the lockfile", "Schedule, at 05:00"));
    }

    [Test]
    public async Task Runs_WhenRunNow_ShouldNameWhoPressedIt()
    {
        var project = await ArrangeAsync();

        var run = await OnlyRunAsync(project, async (c, r) => await RitualSeeds.InsertRunAsync(c, r, "skipped", "stillRunning", "manual", createdAt: Due, startedBy: SeedIds.Users.Priya));

        (run["startedByLabel"]!.GetValue<string>(), run["trigger"]!.GetValue<string>()).ShouldBe(("Priya, Run now", "manual"));
    }

    [Test]
    public async Task Runs_WhenCompleted_ShouldSayHowLongTheyTook()
    {
        var project = await ArrangeAsync();

        var run = await OnlyRunAsync(
            project,
            async (c, r) =>
            {
                var (_, session) = await StartedAsync(c, r, project, "completed");
                await c.ExecuteAsync("UPDATE agent_session SET ended_at = @ended WHERE id = @session", new { ended = Due.AddMinutes(14).AddSeconds(30), session });
            });

        run["tookLabel"]!.GetValue<string>().ShouldBe("14 min");
    }

    [Test]
    public async Task Runs_WhenNotStarted_ShouldHaveNoTookLabel()
    {
        var project = await ArrangeAsync();

        var run = await OnlyRunAsync(project, async (c, r) => await NotStartedAsync(c, r, "skipped", "stillRunning"));

        run["tookLabel"].ShouldBeNull();
    }
}
