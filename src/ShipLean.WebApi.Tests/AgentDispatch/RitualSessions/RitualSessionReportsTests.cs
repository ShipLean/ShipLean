using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;

namespace ShipLean.WebApi.Tests.AgentDispatch.RitualSessions;

// A ritual's session has no work item: what the agent reports on it moves the session, and never writes a comment or an item link.
[TestFixture]
public class RitualSessionReportsTests : RitualSessionFixture
{
    private const string PullRequest = "https://github.com/ShipLean/ShipLean/pull/12";

    [Test]
    public async Task Thought_OnARitualSession_ShouldKeepItWorking()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database, "submitted");

        await ReportAsync(run, "thought");

        (await StateAsync(database, run.SessionId)).ShouldBe("working");
        (await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM agent_activity WHERE session_id = @id", new { id = run.SessionId })).ShouldBe(1);
    }

    [Test]
    public async Task Elicitation_OnARitualSession_ShouldWaitForAnAnswer()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database);

        await ReportAsync(run, "elicitation", "Which repository?");

        (await StateAsync(database, run.SessionId)).ShouldBe("inputRequired");
        (await CommentsAsync(database, run.ProjectId)).ShouldBe(0);
        CommentWrites.ShouldBeEmpty();
    }

    [Test]
    public async Task Response_OnARitualSession_ShouldCompleteItAndPostNoComment()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database);

        await ReportAsync(run, "response", "All packages are current.");

        (await StateAsync(database, run.SessionId)).ShouldBe("completed");
        (await database.QuerySingleAsync<string>("SELECT end_reason FROM agent_session WHERE id = @id", new { id = run.SessionId })).ShouldBe(AgentEndReasons.Completed);
        (await CommentsAsync(database, run.ProjectId)).ShouldBe(0);
        CommentWrites.ShouldBeEmpty();
    }

    [Test]
    public async Task Response_OnAStoppedRitualSession_ShouldCancelIt()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database);
        await database.ExecuteAsync("UPDATE agent_session SET stop_requested_at = now() WHERE id = @id", new { id = run.SessionId });

        await ReportAsync(run, "response", "Stopped.");

        (await StateAsync(database, run.SessionId)).ShouldBe("canceled");
    }

    [Test]
    public async Task Error_OnARitualSession_ShouldFailItAndPostNoComment()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database);

        await ReportAsync(run, "error", "The repository could not be read.");

        (await StateAsync(database, run.SessionId)).ShouldBe("failed");
        (await database.QuerySingleAsync<string>("SELECT end_reason FROM agent_session WHERE id = @id", new { id = run.SessionId })).ShouldBe(AgentEndReasons.AgentError);
        (await CommentsAsync(database, run.ProjectId)).ShouldBe(0);
        CommentWrites.ShouldBeEmpty();
    }

    [Test]
    public async Task PullRequestLink_OnARitualSession_ShouldBeKeptOnTheSessionAndLinkNoItem()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database);
        await using var scope = Host.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<IAgentReports>().UpdateSessionAsync(
            new AgentReporter(run.ConnectionId, "Relay"), run.SessionId, new AgentSessionChange(null, [new AgentExternalUrl("Update packages", PullRequest)], null, null));

        (await database.QuerySingleAsync<string>("SELECT external_urls::text FROM agent_session WHERE id = @id", new { id = run.SessionId })).ShouldContain(PullRequest);
        Links.Urls.ShouldBeEmpty();
    }

    [Test]
    public async Task Plan_OnARitualSession_ShouldBeKept()
    {
        await using var database = await OpenDatabaseAsync();
        var run = await ArrangeAsync(database);
        await using var scope = Host.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<IAgentReports>().UpdateSessionAsync(
            new AgentReporter(run.ConnectionId, "Relay"), run.SessionId, new AgentSessionChange(null, null, null, [new AgentPlanStep("Read the lock file", "inProgress")]));

        (await database.QuerySingleAsync<string>("SELECT plan::text FROM agent_session WHERE id = @id", new { id = run.SessionId })).ShouldContain("Read the lock file");
    }
}
