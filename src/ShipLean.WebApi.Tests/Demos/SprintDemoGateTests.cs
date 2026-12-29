using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Retros;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.AgentDispatch;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Demos;

// The sprint demo waits for the sprint's retro analysis: when it counts as saved, and how a waiting demo starts. The analysis writer is this
// test itself: it saves a row and releases, as the writer does after its store commits.
[TestFixture]
public class SprintDemoGateTests : McpFixture
{
    private readonly UploadUrlPrompt _prompt = new();
    private readonly WriterInTheMiddle _writer = new();

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        DemoRunCalls.UseNamedDataAndUrlPrompt(services, _prompt);
        services.RemoveAll<ISprintDemoGate>();
        services.AddScoped<ISprintDemoGate>(provider => new GateWithWriter(ActivatorUtilities.CreateInstance<SprintDemoGate>(provider), _writer));
    };

    [TearDown]
    public void ResetDoubles()
    {
        _prompt.Fail = false;
        _writer.OnCheck = 0;
    }

    private IReadOnlyList<UsageEvent> HeldEventsOf(Guid projectId)
        => [.. ((RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>()).Events
            .Where(e => e.Name == UsageEventNames.SprintDemoHeldForAnalysis && e.ProjectId == projectId)];

    private async Task<bool> IsReadyAsync(Guid sprintId)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISprintDemoGate>().IsReadyAsync(sprintId, CancellationToken.None);
    }

    private async Task ReleaseAsync(Guid projectId, Guid sprintId)
    {
        using var scope = Host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ISprintDemoGate>().ReleaseAsync(projectId, sprintId, CancellationToken.None);
    }

    private static Task SaveAnalysisAsync(NpgsqlConnection database, Guid projectId, Guid sprintId)
        => SavedAnalysis.InsertAsync(database, projectId, sprintId, SeedIds.Users.Joel, TimeProvider.System.GetUtcNow());

    // A closed sprint whose demo the button asked for before there was an analysis.
    private async Task<(Guid ProjectId, Guid SprintId)> WaitingDemoAsync(NpgsqlConnection database)
    {
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api, analysed: false);
        using var response = await DemoRunCalls.ButtonAsync(Api, sprintId);
        response.EnsureSuccessStatusCode();
        return (project.Id, sprintId);
    }

    private static async Task<(bool Waits, string? Message)> StateAsync(NpgsqlConnection database, Guid sprintId)
        => await database.QuerySingleAsync<(bool Waits, string? Message)>(
            "SELECT demo_waits_for_analysis AS waits, demo_blocked_message AS message FROM sprint WHERE id = @sprintId", new { sprintId });

    private static async Task<int> SessionsInProjectAsync(NpgsqlConnection database, Guid projectId)
        => await database.ExecuteScalarAsync<int>(
            "SELECT count(*) FROM agent_session s JOIN work_item w ON w.id = s.work_item_id WHERE w.project_id = @projectId", new { projectId });

    [Test]
    public async Task IsReady_WhenTheAnalysisIsFromBeforeTheClose_ShouldBeFalse()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api, analysed: false);
        var closedAt = TimeProvider.System.GetUtcNow().AddDays(-1);
        await database.ExecuteAsync("UPDATE sprint SET closed_at = @closedAt WHERE id = @sprintId", new { closedAt, sprintId });
        await SavedAnalysis.InsertAsync(database, project.Id, sprintId, SeedIds.Users.Joel, closedAt.AddHours(-1));

        (await IsReadyAsync(sprintId)).ShouldBeFalse();
        await SaveAnalysisAsync(database, project.Id, sprintId);
        (await IsReadyAsync(sprintId)).ShouldBeTrue();
    }

    [Test]
    public async Task IsReady_WhenTheAnalysisCoversOnlyOneFeature_ShouldBeFalse()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api, analysed: false);
        await SaveAnalysisAsync(database, project.Id, sprintId);
        await database.ExecuteAsync("UPDATE retro_analysis SET scope_kind = 'feature' WHERE sprint_id = @sprintId", new { sprintId });

        (await IsReadyAsync(sprintId)).ShouldBeFalse();
    }

    [Test]
    public async Task IsReady_WhenTheAnalysisIsArchived_ShouldBeFalse()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api);
        await database.ExecuteAsync("UPDATE retro_analysis SET archived_at = now() WHERE sprint_id = @sprintId", new { sprintId });

        (await IsReadyAsync(sprintId)).ShouldBeFalse();
    }

    private static Task AddMemberAsync(NpgsqlConnection database, Guid projectId, Guid userId)
        => database.ExecuteAsync(
            """
            INSERT INTO project_member (id, project_id, user_id, role, created_at, updated_at)
            SELECT @id, project_id, @userId, role, now(), now() FROM project_member WHERE project_id = @projectId AND user_id = @admin
            """,
            new { id = Guid.NewGuid(), projectId, userId, admin = SeedIds.Users.Joel });

    [Test]
    public async Task Release_WhenTheRequesterLeftTheProject_ShouldStartNothingAndSaySo()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId) = await WaitingDemoAsync(database);
        await AddMemberAsync(database, projectId, SeedIds.Users.Kai);
        await database.ExecuteAsync("UPDATE project_member SET archived_at = now() WHERE project_id = @projectId AND user_id = @by", new { projectId, by = SeedIds.Users.Kai });
        await database.ExecuteAsync("UPDATE sprint SET demo_requested_by = @by WHERE id = @sprintId", new { by = SeedIds.Users.Kai, sprintId });
        await SaveAnalysisAsync(database, projectId, sprintId);

        await ReleaseAsync(projectId, sprintId);

        (await StateAsync(database, sprintId)).ShouldBe((false, SprintDemoGate.RequesterLeftMessage));
        (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldBeNull();
        (await SessionsInProjectAsync(database, projectId)).ShouldBe(0);
    }

    [Test]
    public async Task Release_WhenTheAnalysisIsFromBeforeTheClose_ShouldKeepWaiting()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId) = await WaitingDemoAsync(database);
        var closedAt = TimeProvider.System.GetUtcNow().AddDays(-1);
        await database.ExecuteAsync("UPDATE sprint SET closed_at = @closedAt WHERE id = @sprintId", new { closedAt, sprintId });
        await SavedAnalysis.InsertAsync(database, projectId, sprintId, SeedIds.Users.Joel, closedAt.AddHours(-1));

        await ReleaseAsync(projectId, sprintId);

        (await StateAsync(database, sprintId)).ShouldBe((true, SprintDemoGate.WaitingMessage));
        (await SessionsInProjectAsync(database, projectId)).ShouldBe(0);
    }

    [Test]
    public async Task Release_WhenTheAgentIsDisconnected_ShouldStartNothingAndSaySo()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId) = await WaitingDemoAsync(database);
        await database.ExecuteAsync("UPDATE project SET agent_connection_id = NULL WHERE id = @projectId", new { projectId });
        await SaveAnalysisAsync(database, projectId, sprintId);

        await ReleaseAsync(projectId, sprintId);

        var state = await StateAsync(database, sprintId);
        state.Waits.ShouldBeFalse();
        state.Message.ShouldNotBeNull().ShouldContain("agent connection");
        (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldBeNull();
    }

    // The other start is one that won while this release was on its way: its session is live and the release is refused.
    [Test]
    public async Task Release_WhenRefusedWhileTheDemoHasALiveSession_ShouldStoreNoMessage()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId) = await WaitingDemoAsync(database);
        await SaveAnalysisAsync(database, projectId, sprintId);
        await ReleaseAsync(projectId, sprintId);
        await database.ExecuteAsync("UPDATE sprint SET demo_waits_for_analysis = true WHERE id = @sprintId", new { sprintId });
        await database.ExecuteAsync("UPDATE project SET agent_connection_id = NULL WHERE id = @projectId", new { projectId });

        await ReleaseAsync(projectId, sprintId);

        (await StateAsync(database, sprintId)).ShouldBe((false, null));
        (await SessionsInProjectAsync(database, projectId)).ShouldBe(1);
    }

    [Test]
    public async Task Hold_WhenTheRequestIsAbortedAfterTheFlag_ShouldStillRelease()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api);
        using var request = new CancellationTokenSource();
        using var scope = Host.Services.CreateScope();
        var services = scope.ServiceProvider;

        await SprintDemoGate.HoldAsync(
            services.GetRequiredService<NpgsqlDataSource>(), services.GetRequiredService<ISprintDemoGate>(), services.GetRequiredService<IProjectEvents>(),
            new AbortsTheRequest(request), TimeProvider.System, new SprintDemoGate.Held(project.Id, sprintId, SeedIds.Users.Joel), request.Token);

        request.IsCancellationRequested.ShouldBeTrue();
        (await SessionsInProjectAsync(database, project.Id)).ShouldBe(1);
    }

    [Test]
    public async Task Release_WhenADemoWaits_ShouldStartItAsTheRequester()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId) = await WaitingDemoAsync(database);
        await AddMemberAsync(database, projectId, SeedIds.Users.Kai);
        await database.ExecuteAsync("UPDATE sprint SET demo_requested_by = @by WHERE id = @sprintId", new { by = SeedIds.Users.Kai, sprintId });
        await SaveAnalysisAsync(database, projectId, sprintId);

        await ReleaseAsync(projectId, sprintId);

        var itemId = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldHaveSingleItem().CreatedBy.ShouldBe(SeedIds.Users.Kai);
        (await database.ExecuteScalarAsync<string>("SELECT demo_requested_via FROM sprint WHERE id = @sprintId", new { sprintId })).ShouldBe("button");
        (await StateAsync(database, sprintId)).ShouldBe((false, null));
    }

    [Test]
    public async Task Release_WhenNothingWaits_ShouldDoNothing()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api);

        await ReleaseAsync(project.Id, sprintId);

        (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldBeNull();
        (await SessionsInProjectAsync(database, project.Id)).ShouldBe(0);
    }

    [Test]
    public async Task Release_WhenCalledTwice_ShouldStartOneSession()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId) = await WaitingDemoAsync(database);
        await SaveAnalysisAsync(database, projectId, sprintId);
        await ReleaseAsync(projectId, sprintId);
        var itemId = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
        // Ended, so a second start would not be refused for a live session.
        await DemoRunCalls.EndSessionsAsync(database, itemId);

        await ReleaseAsync(projectId, sprintId);

        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldHaveSingleItem();
        (await DemoRunCalls.TokensAsync(database, itemId)).ShouldBe(1);
    }

    [Test]
    public async Task Release_WhenTheStartFails_ShouldStoreTheMessageAndNotThrow()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId) = await WaitingDemoAsync(database);
        await SaveAnalysisAsync(database, projectId, sprintId);
        _prompt.Fail = true;

        await Should.NotThrowAsync(() => ReleaseAsync(projectId, sprintId));

        (await StateAsync(database, sprintId)).ShouldBe((false, SprintDemoAutomaticRun.FailedMessage));
        (await SessionsInProjectAsync(database, projectId)).ShouldBe(0);
    }

    // The writer saves and releases before the flag is set (the first check), or after it (the second).
    [TestCase(1)]
    [TestCase(2)]
    public async Task Race_AnalysisSavedWhileTheDemoStartsToWait_ShouldStartExactlyOneSession(int onCheck)
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api, analysed: false);
        _writer.Arrange(onCheck, async () =>
        {
            await using var own = await OpenDatabaseAsync();
            await SaveAnalysisAsync(own, project.Id, sprintId);
            await ReleaseAsync(project.Id, sprintId);
        });

        using var response = await DemoRunCalls.ButtonAsync(Api, sprintId);

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var itemId = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldHaveSingleItem();
        (await DemoRunCalls.TokensAsync(database, itemId)).ShouldBe(1);
        (await StateAsync(database, sprintId)).ShouldBe((false, null));
    }

    [Test]
    public async Task Hold_WhenADemoIsHeld_ShouldCountItOnce()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId) = await WaitingDemoAsync(database);

        using var again = await DemoRunCalls.ButtonAsync(Api, sprintId);

        again.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK, await again.Content.ReadAsStringAsync());
        HeldEventsOf(projectId).ShouldHaveSingleItem();
    }

    // The hold counts itself right after the flag is set, so this aborts the request at that point.
    private sealed class AbortsTheRequest(CancellationTokenSource request) : IUsageEvents
    {
        public void Track(UsageEvent usageEvent) => request.Cancel();
    }

    // What the analysis writer does, run just around the Nth readiness check of a hold.
    private sealed class WriterInTheMiddle
    {
        private Func<Task> _write = () => Task.CompletedTask;
        private int _checks;

        public int OnCheck { get; set; }

        public void Arrange(int onCheck, Func<Task> write) => (OnCheck, _write, _checks) = (onCheck, write, 0);

        public async Task<bool> CheckAsync(Func<Task<bool>> check)
        {
            var number = OnCheck == 0 ? 0 : ++_checks;
            // The first check answers before the write, the second after it: the two sides of the flag being set.
            if (number == 1 && OnCheck == 1)
            {
                var before = await check();
                await _write();
                return before;
            }

            if (number == 2 && OnCheck == 2)
            {
                await _write();
            }

            return await check();
        }
    }

    private sealed class GateWithWriter(SprintDemoGate gate, WriterInTheMiddle writer) : ISprintDemoGate
    {
        public Task<bool> IsReadyAsync(Guid sprintId, CancellationToken cancellationToken)
            => writer.CheckAsync(() => gate.IsReadyAsync(sprintId, cancellationToken));

        public Task ReleaseAsync(Guid projectId, Guid sprintId, CancellationToken cancellationToken) => gate.ReleaseAsync(projectId, sprintId, cancellationToken);
    }
}
