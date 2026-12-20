using System.Net;
using System.Text.Json.Nodes;
using Dapper;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Identity;

namespace ShipLean.WebApi.Tests.Rituals.Runs;

// Run now over HTTP, on the real run starter and the real ritual sessions: who may press it, what it answers when it can't start, the
// minute between two presses and a ritual that is switched off.
[TestFixture]
public class RitualRunNowTests : ApiFixture
{
    private static string Url(Guid projectId, Guid ritual) => $"api/projects/{projectId}/rituals/{ritual}/run-now";

    private sealed record Failure(HttpStatusCode Status, string Code, string Message);

    private static async Task<Failure> FailureAsync(HttpResponseMessage response)
    {
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        var error = body["error"] ?? body;
        return new Failure(response.StatusCode, error["code"]!.GetValue<string>(), error["message"]!.GetValue<string>());
    }

    private async Task<(RitualRunsArrange.Arranged Project, Guid Ritual)> ArrangeAsync(bool ritualsOn = true, bool withConnection = true, bool enabled = true)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, ritualsOn, withConnection);
        var ritual = await new RitualSeeds(project.ProjectId).WithEnabled(enabled).InsertAsync(connection);
        return (project, ritual);
    }

    [Test]
    public async Task RunNow_ForAnAdmin_ShouldStartARunActingAsThemAndStartASession()
    {
        var (project, ritual) = await ArrangeAsync();

        using var response = await Api.PostJsonAsync(Url(project.ProjectId, ritual));

        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        var runId = JsonNode.Parse(text)!["runId"]!.GetValue<Guid>();
        await using var connection = await OpenDatabaseAsync();
        var run = await RitualRunsArrange.ReadRunAsync(connection, runId);
        var session = await connection.QuerySingleAsync<(string Mode, string State, Guid CreatedBy)>(
            "SELECT mode, state, created_by FROM agent_session WHERE id = @id", new { id = run.AgentSessionId });
        (run.Outcome, run.Trigger, run.StartedBy, run.ActsAs, session).ShouldBe(("started", "manual", SeedIds.Users.Joel, SeedIds.Users.Joel, ("ritual", "submitted", SeedIds.Users.Joel)));
    }

    [Test]
    public async Task RunNow_ForAMember_ShouldBeForbiddenAndStartNothing()
    {
        var (project, ritual) = await ArrangeAsync();

        using var response = await Api.ActingAs(TestUser.Mei).PostJsonAsync(Url(project.ProjectId, ritual));

        await using var connection = await OpenDatabaseAsync();
        ((await FailureAsync(response)).Code, await RitualRunsArrange.CountRunsAsync(connection, ritual)).ShouldBe((ApiErrorCodes.Forbidden, 0));
    }

    [Test]
    public async Task RunNow_WhenPressedTwiceAtTheSameMoment_ShouldStartOneRun()
    {
        var (project, ritual) = await ArrangeAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Api.PostJsonAsync(Url(project.ProjectId, ritual))));

        await using var connection = await OpenDatabaseAsync();
        var statuses = responses.Select(r => (int)r.StatusCode).Order().ToList();
        var live = await connection.QuerySingleAsync<int>("SELECT count(*)::int FROM agent_session WHERE ritual_id = @ritual", new { ritual });
        (statuses[0], statuses[1] is 409 or 429, await RitualRunsArrange.CountRunsAsync(connection, ritual), live).ShouldBe((200, true, 1, 1));
    }

    [Test]
    public async Task RunNow_WithinAMinuteOfTheLastRunNow_ShouldBeRateLimited()
    {
        var (project, ritual) = await ArrangeAsync();
        using var first = await Api.PostJsonAsync(Url(project.ProjectId, ritual));
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE agent_session SET state = 'completed' WHERE ritual_id = @ritual", new { ritual });

        using var second = await Api.PostJsonAsync(Url(project.ProjectId, ritual));

        (first.StatusCode, (await FailureAsync(second)).Code, await RitualRunsArrange.CountRunsAsync(connection, ritual)).ShouldBe((HttpStatusCode.OK, ApiErrorCodes.RateLimited, 1));
    }

    [Test]
    public async Task RunNow_WhenTheLastRunNowIsOlderThanAMinute_ShouldStartAgain()
    {
        var (project, ritual) = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        var (_, _) = await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, "completed", trigger: "manual", startedBy: SeedIds.Users.Joel, createdAt: TimeProvider.System.GetUtcNow().AddMinutes(-2));

        using var response = await Api.PostJsonAsync(Url(project.ProjectId, ritual));

        (response.StatusCode, await RitualRunsArrange.CountRunsAsync(connection, ritual)).ShouldBe((HttpStatusCode.OK, 2));
    }

    [Test]
    public async Task RunNow_WhenTheRitualIsSwitchedOff_ShouldStillRunAndLeaveNextDueAtNull()
    {
        var (project, ritual) = await ArrangeAsync(enabled: false);

        using var response = await Api.PostJsonAsync(Url(project.ProjectId, ritual));

        await using var connection = await OpenDatabaseAsync();
        var due = await connection.QuerySingleAsync<DateTimeOffset?>("SELECT next_due_at FROM ritual WHERE id = @ritual", new { ritual });
        (response.StatusCode, due, await RitualRunsArrange.CountRunsAsync(connection, ritual)).ShouldBe((HttpStatusCode.OK, null, 1));
    }

    [Test]
    public async Task RunNow_ShouldNotMoveNextDueAt()
    {
        var (project, ritual) = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        var before = await connection.QuerySingleAsync<DateTimeOffset>("SELECT next_due_at FROM ritual WHERE id = @ritual", new { ritual });

        using var response = await Api.PostJsonAsync(Url(project.ProjectId, ritual));

        var after = await connection.QuerySingleAsync<DateTimeOffset>("SELECT next_due_at FROM ritual WHERE id = @ritual", new { ritual });
        (response.StatusCode, after).ShouldBe((HttpStatusCode.OK, before));
    }

    [Test]
    public async Task RunNow_WhenRitualsIsOff_ShouldBeRitualsDisabled()
    {
        var (project, ritual) = await ArrangeAsync(ritualsOn: false);

        using var response = await Api.PostJsonAsync(Url(project.ProjectId, ritual));

        var failure = await FailureAsync(response);
        (failure.Status, failure.Code).ShouldBe((HttpStatusCode.Forbidden, ApiErrorCodes.RitualsDisabled));
    }

    [Test]
    public async Task RunNow_ForAnUnknownRitualOrOneOfAnotherProject_ShouldBeNotFound()
    {
        var (project, _) = await ArrangeAsync();
        var (_, other) = await ArrangeAsync();

        using var unknown = await Api.PostJsonAsync(Url(project.ProjectId, Guid.NewGuid()));
        using var elsewhere = await Api.PostJsonAsync(Url(project.ProjectId, other));

        ((await FailureAsync(unknown)).Code, (await FailureAsync(elsewhere)).Code).ShouldBe((ApiErrorCodes.NotFound, ApiErrorCodes.NotFound));
    }

    [TestCase("working", "This ritual is already running.")]
    [TestCase("inputRequired", "This ritual is waiting for an answer.")]
    public async Task RunNow_WhenARunIsLiveOrWaiting_ShouldBeAConflictWithItsMessageAndWriteNoRun(string sessionState, string message)
    {
        var (project, ritual) = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, sessionState);

        using var response = await Api.PostJsonAsync(Url(project.ProjectId, ritual));

        (await FailureAsync(response), await RitualRunsArrange.CountRunsAsync(connection, ritual)).ShouldBe((new Failure(HttpStatusCode.Conflict, ApiErrorCodes.Conflict, message), 1));
    }

    [Test]
    public async Task RunNow_WhenThereIsNoConnection_ShouldBeBlockedWithTheStartAgentMessageAndKeepTheRunInTheList()
    {
        var (project, ritual) = await ArrangeAsync(withConnection: false);

        using var response = await Api.PostJsonAsync(Url(project.ProjectId, ritual));

        var failure = await FailureAsync(response);
        using var list = await Api.GetAsync($"api/projects/{project.ProjectId}/rituals/{ritual}/runs");
        var runs = JsonNode.Parse(await list.Content.ReadAsStringAsync())!["runs"]!.AsArray();
        (failure, runs.Count, runs[0]!["state"]!.GetValue<string>(), runs[0]!["reason"]!.GetValue<string>())
            .ShouldBe((new Failure(HttpStatusCode.UnprocessableEntity, ApiErrorCodes.Blocked, AgentStartMessages.For(AgentStartBlock.NoConnection)), 1, "blocked", "noConnection"));
    }
}
