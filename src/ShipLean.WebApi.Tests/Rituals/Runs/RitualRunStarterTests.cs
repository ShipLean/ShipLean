using System.Net;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Features.Rituals.Runs;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Rituals;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Rituals;

namespace ShipLean.WebApi.Tests.Rituals.Runs;

// The run starter against the database, with the fake ritual sessions: each start rule, the order of the rules, who a run acts as, a rolled-back
// start, the missed run and where it sorts. A started run needs a real session row, so a test that starts one seeds a finished session and the
// fake answers its id.
[TestFixture]
public class RitualRunStarterTests : ApiFixture
{
    private static readonly DateTimeOffset Due = new(2030, 3, 4, 19, 0, 0, TimeSpan.Zero);

    private FakeRitualSessions Sessions { get; } = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.Replace(ServiceDescriptor.Singleton<IRitualSessions>(Sessions));

    private async Task<RitualRunStarted> StartAsync(RitualRunRequest request, bool commit = true)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var source = scope.ServiceProvider.GetRequiredService<NpgsqlDataSource>();
        await using var connection = await source.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var started = await scope.ServiceProvider.GetRequiredService<IRitualRunStarter>().StartAsync(transaction, request, default);
        if (commit)
        {
            await transaction.CommitAsync();
        }
        else
        {
            await transaction.RollbackAsync();
        }

        return started;
    }

    // The sessions this ritual's starts asked for: the fake is shared by every test of the fixture.
    private IReadOnlyList<RitualSessionStart> StartsFor(Guid ritual)
        => [.. Sessions.Calls.Where(c => c.Method == nameof(IRitualSessions.StartAsync)).Select(c => (RitualSessionStart)c.Arguments[0]!).Where(s => s.RitualId == ritual)];

    private static RitualRunRequest Scheduled(Guid ritual) => new(ritual, RitualRunTrigger.Schedule, Due, null);

    private static RitualRunRequest Manual(Guid ritual, Guid by) => new(ritual, RitualRunTrigger.Manual, null, by);

    private async Task<Guid> FinishedSessionAnswersAsync(NpgsqlConnection connection, Guid ritual, Guid connectionId)
    {
        var session = await AgentSessionSeeds.ForRitual(ritual, connectionId).WithState("completed").InsertAsync(connection);
        Sessions.OnStart = _ => session;
        return session;
    }

    [Test]
    public async Task Start_WhenRitualsIsOff_ShouldBlockWithRitualsOff()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api, ritualsOn: false);
        var ritual = await new RitualSeeds(project.ProjectId).InsertAsync(connection);

        var started = await StartAsync(Scheduled(ritual));

        (started.Outcome, started.Reason, started.SessionId, StartsFor(ritual).Count).ShouldBe((RitualRunOutcome.Blocked, RitualRunReason.RitualsOff, null, 0));
    }

    [Test]
    public async Task Start_WhenThePersonItActsAsLeft_ShouldBlockWithActorLeft()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api);
        var ritual = await new RitualSeeds(project.ProjectId).WithSavedBy(SeedIds.Users.Kai).InsertAsync(connection);

        var started = await StartAsync(Scheduled(ritual));

        (started.Outcome, started.Reason, StartsFor(ritual).Count).ShouldBe((RitualRunOutcome.Blocked, RitualRunReason.ActorLeft, 0));
    }

    [Test]
    public async Task Start_WhenTheProjectHasNoConnection_ShouldBlockWithNoConnection()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api, withConnection: false);
        var ritual = await new RitualSeeds(project.ProjectId).InsertAsync(connection);

        var started = await StartAsync(Scheduled(ritual));

        (started.Outcome, started.Reason, StartsFor(ritual).Count).ShouldBe((RitualRunOutcome.Blocked, RitualRunReason.NoConnection, 0));
    }

    [Test]
    public async Task Start_WhenTheConnectionIsArchived_ShouldBlockWithNoConnection()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api);
        var ritual = await new RitualSeeds(project.ProjectId).InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE agent_connection SET archived_at = now() WHERE id = @id", new { id = project.ConnectionId });

        var started = await StartAsync(Scheduled(ritual));

        (started.Outcome, started.Reason, StartsFor(ritual).Count).ShouldBe((RitualRunOutcome.Blocked, RitualRunReason.NoConnection, 0));
    }

    [Test]
    public async Task Start_WhenTheProjectHasNoRepository_ShouldBlockWithNoRepository()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api, withRepository: false);
        var ritual = await new RitualSeeds(project.ProjectId).InsertAsync(connection);

        var started = await StartAsync(Scheduled(ritual));

        (started.Outcome, started.Reason, StartsFor(ritual).Count).ShouldBe((RitualRunOutcome.Blocked, RitualRunReason.NoRepository, 0));
    }

    [Test]
    public async Task Start_WhenTheLastRunWaitsForAnAnswer_ShouldSkipWithWaitingForAnswer()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api);
        var ritual = await new RitualSeeds(project.ProjectId).InsertAsync(connection);
        await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, "inputRequired");

        var started = await StartAsync(Scheduled(ritual));

        (started.Outcome, started.Reason, StartsFor(ritual).Count).ShouldBe((RitualRunOutcome.Skipped, RitualRunReason.WaitingForAnswer, 0));
    }

    [TestCase("working")]
    [TestCase("submitted")]
    public async Task Start_WhenTheLastRunIsLive_ShouldSkipWithStillRunning(string sessionState)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api);
        var ritual = await new RitualSeeds(project.ProjectId).InsertAsync(connection);
        await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, sessionState);

        var started = await StartAsync(Scheduled(ritual));

        (started.Outcome, started.Reason, StartsFor(ritual).Count).ShouldBe((RitualRunOutcome.Skipped, RitualRunReason.StillRunning, 0));
    }

    [Test]
    public async Task Start_WhenNothingStopsIt_ShouldStartTheSessionOnTheProjectsConnectionAndWriteAStartedRun()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api);
        var ritual = await new RitualSeeds(project.ProjectId).WithName("Nightly check").WithPrompt("Check the links.").InsertAsync(connection);
        await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, "completed");
        var session = await FinishedSessionAnswersAsync(connection, ritual, project.ConnectionId);

        var started = await StartAsync(Scheduled(ritual));

        var row = await RitualRunsArrange.ReadRunAsync(connection, started.RunId);
        var call = StartsFor(ritual).Single();
        (started.Outcome, started.Reason, started.SessionId, started.ProjectId, row.Outcome, row.AgentSessionId, row.ClaimedByHost, call)
            .ShouldBe((
                RitualRunOutcome.Started, null, session, project.ProjectId, "started", session, System.Net.Dns.GetHostName(),
                new RitualSessionStart(ritual, started.RunId, project.ProjectId, "Nightly check", "Check the links.", Due, SeedIds.Users.Joel, project.ConnectionId, RitualRunsArrange.RepoUrl, RitualRunsArrange.BaseBranch)));
    }

    [Test]
    public async Task Start_WhenTheRitualHasItsOwnConnection_ShouldUseItInsteadOfTheProjects()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api, withConnection: false);
        var own = await RitualRunsArrange.ConnectionAsync(Api);
        var ritual = await new RitualSeeds(project.ProjectId).WithConnection(own).InsertAsync(connection);
        await FinishedSessionAnswersAsync(connection, ritual, own);

        var started = await StartAsync(Scheduled(ritual));

        (started.Outcome, StartsFor(ritual).Single().ConnectionId).ShouldBe((RitualRunOutcome.Started, own));
    }

    // The rules that apply, by name: off, actorLeft, noConnection, noRepository, live.
    [TestCase("off actorLeft noConnection noRepository live", RitualRunReason.RitualsOff, TestName = "Start_WhenEveryRuleApplies_RitualsOffWins")]
    [TestCase("actorLeft noConnection noRepository live", RitualRunReason.ActorLeft, TestName = "Start_WhenActorLeftAndLaterRulesApply_ActorLeftWins")]
    [TestCase("noConnection noRepository live", RitualRunReason.NoConnection, TestName = "Start_WhenNoConnectionAndLaterRulesApply_NoConnectionWins")]
    [TestCase("noRepository live", RitualRunReason.NoRepository, TestName = "Start_WhenNoRepositoryAndARunIsLive_NoRepositoryWins")]
    public async Task Start_WhenTwoRulesApply_ShouldApplyTheEarlierOne(string applying, RitualRunReason expected)
    {
        var rules = applying.Split(' ');
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(
            connection, Api, ritualsOn: !rules.Contains("off"), withConnection: !rules.Contains("noConnection"), withRepository: !rules.Contains("noRepository"));
        var ritual = await new RitualSeeds(project.ProjectId).WithSavedBy(rules.Contains("actorLeft") ? SeedIds.Users.Kai : SeedIds.Users.Joel).InsertAsync(connection);
        if (rules.Contains("live"))
        {
            await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, "working");
        }

        var started = await StartAsync(Scheduled(ritual));

        started.Reason.ShouldBe(expected);
    }

    [Test]
    public async Task Start_ForAScheduledRunAndForRunNow_ShouldActAsTheSaverAndAsTheAdminWhoPressed()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api);
        var ritual = await new RitualSeeds(project.ProjectId).WithSavedBy(SeedIds.Users.Priya).InsertAsync(connection);
        await FinishedSessionAnswersAsync(connection, ritual, project.ConnectionId);
        var scheduled = await StartAsync(Scheduled(ritual));
        var second = await FinishedSessionAnswersAsync(connection, ritual, project.ConnectionId);
        var manual = await StartAsync(Manual(ritual, SeedIds.Users.Joel));

        var (a, b) = (await RitualRunsArrange.ReadRunAsync(connection, scheduled.RunId), await RitualRunsArrange.ReadRunAsync(connection, manual.RunId));
        var actors = StartsFor(ritual).Select(c => c.ActsAs).ToList();
        (a.ActsAs, a.StartedBy, a.Trigger, b.ActsAs, b.StartedBy, b.Trigger, second == manual.SessionId)
            .ShouldBe((SeedIds.Users.Priya, null, "schedule", SeedIds.Users.Joel, SeedIds.Users.Joel, "manual", true));
        actors.ShouldBe([SeedIds.Users.Priya, SeedIds.Users.Joel]);
    }

    [Test]
    public async Task Start_WhenTheCallerRollsBack_ShouldLeaveNoRun()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api, withConnection: false);
        var ritual = await new RitualSeeds(project.ProjectId).InsertAsync(connection);

        var started = await StartAsync(Scheduled(ritual), commit: false);

        (started.Outcome, await RitualRunsArrange.CountRunsAsync(connection, ritual)).ShouldBe((RitualRunOutcome.Blocked, 0));
    }

    [Test]
    public async Task Start_WhenAMissedRunWasWrittenAMomentAgoWhileARunIsStillWorking_ShouldSkipWithStillRunning()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api);
        var ritual = await new RitualSeeds(project.ProjectId).InsertAsync(connection);
        await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, "working", createdAt: Due.AddHours(-3));
        await RitualSeeds.InsertRunAsync(connection, ritual, "skipped", "missed", scheduledFor: Due.AddHours(-1), missedCount: 2, lateLimitMinutes: 60);

        var started = await StartAsync(Scheduled(ritual));

        (started.Outcome, started.Reason).ShouldBe((RitualRunOutcome.Skipped, RitualRunReason.StillRunning));
    }

    [Test]
    public async Task Start_WhenAMissedRunWasWrittenAMomentAgoWhileARunWaitsForAnAnswer_ShouldSkipWithWaitingForAnswer()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api);
        var ritual = await new RitualSeeds(project.ProjectId).InsertAsync(connection);
        await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, "inputRequired", createdAt: Due.AddHours(-3));
        await RitualSeeds.InsertRunAsync(connection, ritual, "skipped", "missed", scheduledFor: Due.AddHours(-1), missedCount: 2, lateLimitMinutes: 60);

        var started = await StartAsync(Scheduled(ritual));

        (started.Outcome, started.Reason).ShouldBe((RitualRunOutcome.Skipped, RitualRunReason.WaitingForAnswer));
    }

    [Test]
    public async Task RecordMissed_ShouldWriteOneSkippedMissedRunWhateverTheStartRulesSay()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api, ritualsOn: false, withConnection: false);
        var ritual = await new RitualSeeds(project.ProjectId).WithSavedBy(SeedIds.Users.Priya).InsertAsync(connection);
        await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, "working");

        var started = await RecordMissedAsync(new RitualMissedRuns(ritual, Due, 3, TimeSpan.FromHours(6)));

        var row = await connection.QuerySingleAsync<(string Outcome, string Reason, int Count, int Limit, DateTimeOffset ScheduledFor, Guid ActsAs, string Trigger)>(
            "SELECT outcome, reason, missed_count, late_limit_minutes, scheduled_for, acts_as, trigger FROM ritual_run WHERE id = @runId", new { runId = started.RunId });
        (started.Outcome, started.Reason, started.SessionId, started.Trigger, row)
            .ShouldBe((RitualRunOutcome.Skipped, RitualRunReason.Missed, null, RitualRunTrigger.Schedule, ("skipped", "missed", 3, 360, Due, SeedIds.Users.Priya, "schedule")));
    }

    [Test]
    public async Task RecordMissed_WhenWrittenInTheTransactionOfAStart_ShouldSortOlderThanTheStartedRun()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api);
        var ritual = await new RitualSeeds(project.ProjectId).WithName("Nightly check").InsertAsync(connection);
        await FinishedSessionAnswersAsync(connection, ritual, project.ConnectionId);

        var (started, missed) = await StartAndRecordMissedAsync(ritual);

        var list = await ReadAsync($"api/projects/{project.ProjectId}/rituals");
        var runs = await ReadAsync($"api/projects/{project.ProjectId}/rituals/{ritual}/runs");
        var lastRun = list["rituals"]!.AsArray().Single()!["lastRun"]!["id"]!.GetValue<Guid>();
        var order = string.Join(',', runs["runs"]!.AsArray().Select(r => r!["id"]!.GetValue<Guid>()));
        (started.Outcome, missed.Reason, lastRun, order).ShouldBe((RitualRunOutcome.Started, RitualRunReason.Missed, started.RunId, $"{started.RunId},{missed.RunId}"));
    }

    private async Task<RitualRunStarted> RecordMissedAsync(RitualMissedRuns missed)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await using var connection = await scope.ServiceProvider.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var written = await scope.ServiceProvider.GetRequiredService<IRitualRunStarter>().RecordMissedAsync(transaction, missed, default);
        await transaction.CommitAsync();
        return written;
    }

    // What the scheduler does after an outage: the started run and the missed one, in one transaction.
    private async Task<(RitualRunStarted Started, RitualRunStarted Missed)> StartAndRecordMissedAsync(Guid ritual)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await using var connection = await scope.ServiceProvider.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var starter = scope.ServiceProvider.GetRequiredService<IRitualRunStarter>();
        var started = await starter.StartAsync(transaction, Scheduled(ritual), default);
        var missed = await starter.RecordMissedAsync(transaction, new RitualMissedRuns(ritual, Due.AddHours(-12), 2, TimeSpan.FromHours(6)), default);
        await transaction.CommitAsync();
        return (started, missed);
    }

    private async Task<JsonNode> ReadAsync(string url)
    {
        using var response = await Api.GetAsync(url);
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonNode.Parse(text)!;
    }
}
