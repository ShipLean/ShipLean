using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Features.Demos.Feature;
using ShipLean.Application.Features.Demos.Feature.Runs;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Retros;
using ShipLean.Contracts.Retros.Analysis;
using ShipLean.Contracts.Retros.Decide;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Prompts;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.AgentDispatch;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Demos;

// A Feature's demo: the button, the hand-over, the wait for the Feature's analysis and its release by the real analysis writer. The demo's
// data and prompt are doubles (the prompt is only the upload link).
[TestFixture]
public class FeatureDemoRunsTests : McpFixture
{
    private const string BaseUrl = "https://planner.example.com";

    private readonly FeatureUploadUrlPrompt _prompt = new();
    private readonly UploadUrlPrompt _sprintPrompt = new();
    private readonly AroundTheCheck _around = new();

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        DemoRunCalls.UseNamedDataAndUrlPrompt(services, _sprintPrompt);
        services.RemoveAll<IFeatureDemoData>();
        services.AddScoped<IFeatureDemoData, FeatureNamedDemoData>();
        services.RemoveAll<IFeatureDemoPrompt>();
        services.AddSingleton<IFeatureDemoPrompt>(_prompt);
        services.RemoveAll<IFeatureDemoGate>();
        services.AddScoped<IFeatureDemoGate>(provider => new WrappedGate(ActivatorUtilities.CreateInstance<FeatureDemoGate>(provider), _around));
    };

    [SetUp]
    public async Task SetTheBaseUrlAsync()
    {
        _prompt.Fail = false;
        _around.Reset();
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE instance_settings SET base_url = @BaseUrl", new { BaseUrl });
    }

    // A project with sprints off, an agent connection and a repository unless left out, and a finished Feature with no analysis.
    private async Task<FeatureDemoArranged> ArrangeAsync(NpgsqlConnection database, bool agent = true, bool analysed = false, bool finished = true)
    {
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api.ActingAs(TestUser.Joel), connection: agent, repository: agent);
        await database.ExecuteAsync("UPDATE project SET sprints_enabled = false WHERE id = @Id", new { arranged.Project.Id });
        var feature = await FeatureDemoRows.FinishedFeatureAsync(database, arranged.Project.Id, finishedAt: TimeProvider.System.GetUtcNow().AddHours(-1));
        if (!finished)
        {
            await ReopenAsync(database, feature.FeatureId);
        }

        if (analysed)
        {
            await InsertAnalysisAsync(database, feature, TimeProvider.System.GetUtcNow());
        }

        return feature;
    }

    private static async Task ReopenAsync(NpgsqlConnection database, Guid featureId)
        => await database.ExecuteAsync(
            """
            UPDATE work_item w SET state_id = (SELECT s.id FROM state s WHERE s.project_id = w.project_id AND s.type = 'feature' AND s.category <> 'completed' ORDER BY s.sort_order LIMIT 1)
            WHERE w.id = @featureId
            """,
            new { featureId });

    private static async Task InsertAnalysisAsync(NpgsqlConnection database, FeatureDemoArranged feature, DateTimeOffset createdAt)
        => await database.ExecuteAsync(
            """
            INSERT INTO retro_analysis (id, project_id, scope_kind, feature_id, created_by_user_id, agent_name, embedding_model, report_markdown, created_at)
            VALUES (@id, @ProjectId, 'feature', @FeatureId, @userId, 'Test agent', 'test-model', 'Test analysis.', @createdAt)
            """,
            new { id = Guid.NewGuid(), feature.ProjectId, feature.FeatureId, userId = SeedIds.Users.Joel, createdAt });

    // What record_retro_analysis does on apply: the real writer stores the analysis and then releases.
    private async Task SaveThroughTheWriterAsync(Guid projectId, Guid? featureId, Guid? sprintId = null, Guid? userId = null)
    {
        var writer = userId ?? SeedIds.Users.Joel;
        Host.ActAs(writer);
        using var scope = Host.Services.CreateScope();
        var request = new RecordRetroAnalysisRequest(new DecideScope(featureId, sprintId, null, null), false, "test-model", null, [], [], [], "Test analysis.");
        var outcome = await scope.ServiceProvider.GetRequiredService<IRetroAnalysisWriter>()
            .ApplyAsync(projectId, request, new RetroActor(writer, "Test agent"), CancellationToken.None);
        outcome.AnalysisId.ShouldNotBeNull();
    }

    private async Task ReleaseAsync(FeatureDemoArranged feature)
    {
        using var scope = Host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IFeatureDemoGate>().ReleaseAsync(feature.ProjectId, feature.FeatureId, CancellationToken.None);
    }

    private async Task<FeatureDemoHandover> ForAgentAsync(Guid featureId, Guid? userId = null)
    {
        Host.ActAs(userId ?? SeedIds.Users.Joel);
        using var scope = Host.Services.CreateScope();
        var runs = ActivatorUtilities.CreateInstance<FeatureDemoRuns>(scope.ServiceProvider);
        return await runs.CreateForAgentAsync(featureId, BaseUrl, "Test agent", null, CancellationToken.None);
    }

    private async Task<HttpResponseMessage> ButtonAsync(FeatureDemoArranged feature)
        => await Api.ActingAs(TestUser.Joel).PostJsonAsync($"api/projects/{feature.ProjectId}/work-items/by-key/{feature.FeatureKey}/demo");

    private async Task PressAsync(FeatureDemoArranged feature)
    {
        using var response = await ButtonAsync(feature);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private async Task<ApiError> RefusedAsync(FeatureDemoArranged feature, HttpStatusCode status)
    {
        using var response = await ButtonAsync(feature);
        return await ShipLean.TestSupport.Fixtures.ApiClient.ReadApiErrorAsync(response, status);
    }

    private static async Task<DemoRow?> RowAsync(NpgsqlConnection database, Guid featureId)
        => await database.QuerySingleOrDefaultAsync<DemoRow>(
            """
            SELECT work_item_id AS itemId, requested_by AS requestedBy, requested_via AS via, requested_at IS NOT NULL AS asked,
                waits_for_analysis AS waits, blocked_message AS message, upload_expires_at IS NOT NULL AS linked
            FROM feature_demo WHERE feature_id = @featureId
            """,
            new { featureId });

    private static async Task<int> ItemsAsync(NpgsqlConnection database, Guid projectId)
        => await database.ExecuteScalarAsync<int>("SELECT count(*) FROM work_item WHERE project_id = @projectId AND type = 'bau'", new { projectId });

    private static async Task<int> SessionsAsync(NpgsqlConnection database, Guid projectId)
        => await database.ExecuteScalarAsync<int>(
            "SELECT count(*) FROM agent_session s JOIN work_item w ON w.id = s.work_item_id WHERE w.project_id = @projectId", new { projectId });

    private async Task<bool> UsableAsync(string token)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ITransferTokens>().FindAsync(TransferKind.Demo, token) is not null;
    }

    [Test]
    public async Task CreateDemo_WhenFeatureIsNotFinished_ShouldRefuseAndChangeNothing()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database, analysed: true, finished: false);

        var error = await RefusedAsync(feature, HttpStatusCode.BadRequest);

        error.Error.ShouldBe(FeatureDemoEligibility.NotFinishedMessage);
        (await RowAsync(database, feature.FeatureId)).ShouldBeNull();
        (await ItemsAsync(database, feature.ProjectId)).ShouldBe(0);
        (await SessionsAsync(database, feature.ProjectId)).ShouldBe(0);
    }

    [Test]
    public async Task CreateDemo_WhenSprintsAreOn_ShouldRefuse()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database, analysed: true);
        await database.ExecuteAsync("UPDATE project SET sprints_enabled = true WHERE id = @ProjectId", new { feature.ProjectId });

        var error = await RefusedAsync(feature, HttpStatusCode.Conflict);

        error.Error.ShouldBe(FeatureDemoEligibility.SprintsOnMessage);
        (await RowAsync(database, feature.FeatureId)).ShouldBeNull();
        (await ItemsAsync(database, feature.ProjectId)).ShouldBe(0);
    }

    [Test]
    public async Task CreateDemo_WhenNoAgentConnectionOrBaseUrl_ShouldRefuse()
    {
        await using var database = await OpenDatabaseAsync();
        var noAgent = await ArrangeAsync(database, agent: false);
        var noBaseUrl = await ArrangeAsync(database);

        var agent = await RefusedAsync(noAgent, HttpStatusCode.BadRequest);
        await database.ExecuteAsync("UPDATE instance_settings SET base_url = ''");
        var url = await RefusedAsync(noBaseUrl, HttpStatusCode.BadRequest);

        agent.Error.ShouldContain("agent connection");
        url.Error.ShouldBe(SprintDemoAutomaticRun.BaseUrlMessage);
        (await RowAsync(database, noAgent.FeatureId)).ShouldBeNull();
        (await RowAsync(database, noBaseUrl.FeatureId)).ShouldBeNull();
    }

    [Test]
    public async Task CreateDemo_WhenAnalysed_ShouldStartOneSessionOnTheFeaturesItem()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database, analysed: true);

        await PressAsync(feature);

        var row = (await RowAsync(database, feature.FeatureId)).ShouldNotBeNull();
        var itemId = row.ItemId.ShouldNotBeNull();
        row.ShouldBe(new DemoRow(itemId, SeedIds.Users.Joel, "button", true, false, null, true));
        (await database.QuerySingleAsync<(string Type, string Title)>("SELECT type, title FROM work_item WHERE id = @itemId", new { itemId }))
            .ShouldBe(("bau", "Guest checkout demo"));
        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldHaveSingleItem().CreatedBy.ShouldBe(SeedIds.Users.Joel);
        var body = await DemoRunCalls.DeliveredBodyAsync(database, itemId);
        (await UsableAsync(DemoRunArrange.TokenIn(body))).ShouldBeTrue();
        (await database.ExecuteScalarAsync<string>("SELECT name FROM transfer_token WHERE work_item_id = @itemId AND kind = 'demo'", new { itemId }))
            .ShouldBe("feature-demo.mp4");
    }

    [Test]
    public async Task CreateDemo_WhenRemade_ShouldUseTheSameItemAndRevokeTheOldLink()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database, analysed: true);
        await PressAsync(feature);
        var itemId = (await RowAsync(database, feature.FeatureId))!.ItemId!.Value;
        var first = DemoRunArrange.TokenIn(await DemoRunCalls.DeliveredBodyAsync(database, itemId));
        await DemoRunCalls.EndSessionsAsync(database, itemId);

        await PressAsync(feature);

        (await RowAsync(database, feature.FeatureId))!.ItemId.ShouldBe(itemId);
        (await ItemsAsync(database, feature.ProjectId)).ShouldBe(1);
        (await UsableAsync(first)).ShouldBeFalse();
        (await DemoRunCalls.LiveTokensAsync(database, itemId)).ShouldBe(1);
    }

    [Test]
    public async Task CreateDemo_WhenASessionIsLive_ShouldRefuseAndKeepItsLink()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database, analysed: true);
        await PressAsync(feature);
        var itemId = (await RowAsync(database, feature.FeatureId))!.ItemId!.Value;
        var token = DemoRunArrange.TokenIn(await DemoRunCalls.DeliveredBodyAsync(database, itemId));
        // A later analysis is not needed for the refusal: it comes before the wait.
        await database.ExecuteAsync("UPDATE retro_analysis SET archived_at = now() WHERE feature_id = @FeatureId", new { feature.FeatureId });

        var error = await RefusedAsync(feature, HttpStatusCode.Conflict);

        error.Error.ShouldBe(FeatureDemoEligibility.LiveSessionMessage);
        (await UsableAsync(token)).ShouldBeTrue();
        (await DemoRunCalls.TokensAsync(database, itemId)).ShouldBe(1);
        (await RowAsync(database, feature.FeatureId))!.Waits.ShouldBeFalse();
        (await SessionsAsync(database, feature.ProjectId)).ShouldBe(1);
    }

    [Test]
    public async Task CreateDemo_WhenPressedTwiceAtOnce_ShouldMakeOneItem()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database, analysed: true);
        // Every press is past its readiness check before any of them makes the item.
        _around.HoldUntil(6);

        var presses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ButtonAsync(feature)));

        presses.Count(response => response.StatusCode == HttpStatusCode.OK).ShouldBeGreaterThanOrEqualTo(1);
        presses.ShouldAllBe(response => response.StatusCode == HttpStatusCode.OK || response.StatusCode == HttpStatusCode.Conflict);
        (await ItemsAsync(database, feature.ProjectId)).ShouldBe(1);
        (await SessionsAsync(database, feature.ProjectId)).ShouldBe(1);
        foreach (var response in presses)
        {
            response.Dispose();
        }
    }

    [Test]
    public async Task CreateForAgent_WhenNoAnalysis_ShouldRefuseAndSayHowToRunOne()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);

        var refused = await Should.ThrowAsync<ApiException>(() => ForAgentAsync(feature.FeatureId));

        refused.Message.ShouldBe(FeatureDemoEligibility.NoAnalysisMessage);
        refused.Message.ShouldContain("with this Feature as the scope");
        (await RowAsync(database, feature.FeatureId)).ShouldBeNull();
        (await ItemsAsync(database, feature.ProjectId)).ShouldBe(0);
    }

    [Test]
    public async Task CreateForAgent_WhenNotAMember_ShouldBeNotFoundAndChangeNothing()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database, analysed: true);

        var refused = await Should.ThrowAsync<ApiException>(() => ForAgentAsync(feature.FeatureId, SeedIds.Users.Kai));

        refused.Code.ShouldBe(ApiErrorCodes.NotFound);
        // An id that doesn't exist gets the same answer, so a stranger can't tell the two apart.
        var unknown = await Should.ThrowAsync<ApiException>(() => ForAgentAsync(Guid.NewGuid(), SeedIds.Users.Kai));
        unknown.Code.ShouldBe(refused.Code);
        unknown.Message.ShouldBe(refused.Message);
        (await ItemsAsync(database, feature.ProjectId)).ShouldBe(0);
    }

    [Test]
    public async Task CreateForAgent_WhenAnalysed_ShouldHandOverTheLinkAndStartNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database, agent: false, analysed: true);

        var handover = await ForAgentAsync(feature.FeatureId);

        var row = (await RowAsync(database, feature.FeatureId)).ShouldNotBeNull();
        row.Via.ShouldBe("mcp");
        row.Linked.ShouldBeTrue();
        handover.FeatureId.ShouldBe(feature.FeatureId);
        handover.FeatureKey.ShouldBe(feature.FeatureKey);
        handover.PageUrl.ShouldStartWith(BaseUrl);
        handover.PageUrl.ShouldEndWith($"/items/{feature.FeatureKey}/demo");
        handover.ItemUrl.ShouldEndWith($"/items/{handover.ItemKey}");
        // The stub renders only the link; the built-in's file list follows it.
        var instructions = handover.Instructions.Split("\n\n## Files\n\n");
        instructions.Length.ShouldBe(2);
        instructions[0].ShouldBe($"Upload to {handover.UploadUrl}");
        instructions[1].ShouldContain("prompt `featureDemo`");
        (await UsableAsync(DemoRunArrange.TokenIn(handover.UploadUrl))).ShouldBeTrue();
        (await SessionsAsync(database, feature.ProjectId)).ShouldBe(0);
    }

    // C: a relay session with no tool for files gets their text; an agent taking a handover gets the list.
    [Test]
    public async Task Prompt_WhenItHasAFile_ShouldInlineItForASessionAndListItForAHandover()
    {
        await using var database = await OpenDatabaseAsync();
        var session = await ArrangeAsync(database, analysed: true);
        var handover = await ArrangeAsync(database, analysed: true);
        foreach (var project in new[] { session.ProjectId, handover.ProjectId })
        {
            await new PromptVersionBuilder(project, PromptKey.FeatureDemo)
                .WithText("Demo.").WithFiles(new PromptFile("clips.md", "Film the clips.")).InUse().InsertAsync(ConnectionString);
        }

        await PressAsync(session);
        var given = await ForAgentAsync(handover.FeatureId);

        var itemId = (await RowAsync(database, session.FeatureId))!.ItemId!.Value;
        var delivery = (await AgentDispatchArrange.DeliveriesAsync(database, itemId)).ShouldHaveSingleItem();
        AgentDispatchArrange.BodyOf(delivery)["guidance"]![0]!["body"]!.GetValue<string>().ShouldContain("Film the clips.");
        given.Instructions.ShouldContain("`clips.md`");
        given.Instructions.ShouldNotContain("Film the clips.");
    }

    [Test]
    public async Task CreateDemo_WhenNoAnalysis_ShouldWaitThenStartWhenItIsSaved()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);

        await PressAsync(feature);
        await PressAsync(feature);

        (await RowAsync(database, feature.FeatureId)).ShouldBe(new DemoRow(null, SeedIds.Users.Joel, "button", true, true, FeatureDemoGate.WaitingMessage, false));
        (await ItemsAsync(database, feature.ProjectId)).ShouldBe(0);
        ((RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>()).Events
            .Count(e => e.Name == UsageEventNames.FeatureDemoHeldForAnalysis && e.ProjectId == feature.ProjectId).ShouldBe(1);

        await SaveThroughTheWriterAsync(feature.ProjectId, feature.FeatureId);

        var row = (await RowAsync(database, feature.FeatureId)).ShouldNotBeNull();
        row.ShouldBe(new DemoRow(row.ItemId, SeedIds.Users.Joel, "button", true, false, null, true));
        (await AgentDispatchArrange.SessionsAsync(database, row.ItemId!.Value)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task SaveAnalysis_WhenSomeoneElseSavesIt_ShouldStartTheDemoAsThePersonWhoAsked()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await database.ExecuteAsync(
            "INSERT INTO project_member (id, project_id, user_id, role) VALUES (@id, @ProjectId, @Priya, 'member')",
            new { id = Guid.NewGuid(), feature.ProjectId, SeedIds.Users.Priya });
        await PressAsync(feature);

        await SaveThroughTheWriterAsync(feature.ProjectId, feature.FeatureId, userId: SeedIds.Users.Priya);

        var row = (await RowAsync(database, feature.FeatureId)).ShouldNotBeNull();
        row.RequestedBy.ShouldBe(SeedIds.Users.Joel);
        (await AgentDispatchArrange.SessionsAsync(database, row.ItemId.ShouldNotBeNull())).ShouldHaveSingleItem().CreatedBy.ShouldBe(SeedIds.Users.Joel);
    }

    [Test]
    public async Task CreateDemo_WhenAnalysisIsFromBeforeTheFeatureFinished_ShouldWait()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await InsertAnalysisAsync(database, feature, TimeProvider.System.GetUtcNow().AddHours(-2));

        await PressAsync(feature);
        await ReleaseAsync(feature);

        (await RowAsync(database, feature.FeatureId))!.Waits.ShouldBeTrue();
        (await SessionsAsync(database, feature.ProjectId)).ShouldBe(0);
    }

    [Test]
    public async Task SaveAnalysis_WhenScopeIsAFeatureUnderIt_ShouldKeepWaiting()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        var child = await new WorkItemBuilder(feature.ProjectId).WithType("feature").WithParent(feature.FeatureId).InsertAsync(database);
        await PressAsync(feature);

        await SaveThroughTheWriterAsync(feature.ProjectId, child);
        await ReleaseAsync(feature);

        (await RowAsync(database, feature.FeatureId))!.Waits.ShouldBeTrue();
        (await SessionsAsync(database, feature.ProjectId)).ShouldBe(0);
    }

    [Test]
    public async Task IsReady_WhenTheAnalysisIsArchived_ShouldBeFalse()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database, analysed: true);
        await database.ExecuteAsync("UPDATE retro_analysis SET archived_at = now() WHERE feature_id = @FeatureId", new { feature.FeatureId });

        await PressAsync(feature);

        (await RowAsync(database, feature.FeatureId))!.Waits.ShouldBeTrue();
    }

    // The writer saves and releases before the flag is set (the first check), or after it (the second).
    [TestCase(1)]
    [TestCase(2)]
    public async Task Race_AnalysisSavedWhileTheDemoStartsToWait_ShouldStartExactlyOneSession(int onCheck)
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        _around.Arrange(onCheck, () => SaveThroughTheWriterAsync(feature.ProjectId, feature.FeatureId));

        await PressAsync(feature);

        var row = (await RowAsync(database, feature.FeatureId)).ShouldNotBeNull();
        row.Waits.ShouldBeFalse();
        row.Message.ShouldBeNull();
        (await AgentDispatchArrange.SessionsAsync(database, row.ItemId!.Value)).ShouldHaveSingleItem();
        (await DemoRunCalls.TokensAsync(database, row.ItemId.Value)).ShouldBe(1);
    }

    // Arranges a demo that waits, then changes something before the analysis is saved.
    private async Task<FeatureDemoArranged> WaitingThenAsync(NpgsqlConnection database, string change)
    {
        var feature = await ArrangeAsync(database);
        await PressAsync(feature);
        await database.ExecuteAsync(change, new { feature.ProjectId, feature.FeatureId });
        return feature;
    }

    private static readonly DemoRow Dropped = new(null, null, null, false, false, null, false);

    private static async Task ShouldHaveStartedNothingAsync(NpgsqlConnection database, FeatureDemoArranged feature)
    {
        (await ItemsAsync(database, feature.ProjectId)).ShouldBe(0);
        (await SessionsAsync(database, feature.ProjectId)).ShouldBe(0);
    }

    [Test]
    public async Task Release_WhenTheFeatureWasReopened_ShouldDropTheRequest()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await PressAsync(feature);
        await ReopenAsync(database, feature.FeatureId);

        await SaveThroughTheWriterAsync(feature.ProjectId, feature.FeatureId);

        (await RowAsync(database, feature.FeatureId)).ShouldBe(Dropped);
        await ShouldHaveStartedNothingAsync(database, feature);
    }

    [Test]
    public async Task Release_WhenSprintsAreBackOn_ShouldDropTheRequest()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await WaitingThenAsync(database, "UPDATE project SET sprints_enabled = true WHERE id = @ProjectId");

        await SaveThroughTheWriterAsync(feature.ProjectId, feature.FeatureId);

        (await RowAsync(database, feature.FeatureId)).ShouldBe(Dropped);
        await ShouldHaveStartedNothingAsync(database, feature);
    }

    private static DemoRow Refused(string message, Guid requestedBy) => new(null, requestedBy, "button", true, false, message, false);

    [Test]
    public async Task Release_WhenTheRequesterLeft_ShouldSaySo()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await PressAsync(feature);
        await database.ExecuteAsync("UPDATE feature_demo SET requested_by = @Kai WHERE feature_id = @FeatureId", new { SeedIds.Users.Kai, feature.FeatureId });

        await SaveThroughTheWriterAsync(feature.ProjectId, feature.FeatureId);

        (await RowAsync(database, feature.FeatureId)).ShouldBe(Refused(FeatureDemoGate.RequesterLeftMessage, SeedIds.Users.Kai));
        await ShouldHaveStartedNothingAsync(database, feature);
    }

    [Test]
    public async Task Release_WhenTheAgentConnectionIsGone_ShouldSaySo()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await WaitingThenAsync(database, "UPDATE project SET agent_connection_id = NULL WHERE id = @ProjectId");

        await SaveThroughTheWriterAsync(feature.ProjectId, feature.FeatureId);

        (await RowAsync(database, feature.FeatureId)).ShouldBe(Refused(AgentStartMessages.For(AgentStartBlock.NoConnection), SeedIds.Users.Joel));
        await ShouldHaveStartedNothingAsync(database, feature);
    }

    [Test]
    public async Task Release_WhenTheBaseUrlIsGone_ShouldSaySo()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await WaitingThenAsync(database, "UPDATE instance_settings SET base_url = ''");

        await SaveThroughTheWriterAsync(feature.ProjectId, feature.FeatureId);

        (await RowAsync(database, feature.FeatureId)).ShouldBe(Refused(SprintDemoAutomaticRun.BaseUrlMessage, SeedIds.Users.Joel));
        await ShouldHaveStartedNothingAsync(database, feature);
    }

    [Test]
    public async Task SaveAnalysis_WhenTheStartFails_ShouldStoreTheMessageAndStillSave()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);
        await PressAsync(feature);
        _prompt.Fail = true;

        await SaveThroughTheWriterAsync(feature.ProjectId, feature.FeatureId);

        var row = (await RowAsync(database, feature.FeatureId)).ShouldNotBeNull();
        row.Waits.ShouldBeFalse();
        row.Message.ShouldBe(FeatureDemoGate.FailedMessage);
        (await SessionsAsync(database, feature.ProjectId)).ShouldBe(0);
        (await database.ExecuteScalarAsync<int>("SELECT count(*) FROM retro_analysis WHERE feature_id = @FeatureId", new { feature.FeatureId })).ShouldBe(1);
    }

    // A failure before the claim: the release logs it and returns, so the save that called it is unharmed.
    [Test]
    public async Task Release_WhenItFailsBeforeTheClaim_ShouldNotThrow()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database);

        using var scope = Host.Services.CreateScope();
        var gate = scope.ServiceProvider.GetRequiredService<IFeatureDemoGate>();

        // A project that does not exist: reading its sprints setting throws.
        await Should.NotThrowAsync(() => gate.ReleaseAsync(Guid.NewGuid(), feature.FeatureId, CancellationToken.None));
    }

    [Test]
    public async Task Release_WhenRefusedWhileTheDemoHasALiveSession_ShouldStoreNoMessage()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await ArrangeAsync(database, analysed: true);
        await PressAsync(feature);
        await database.ExecuteAsync("UPDATE feature_demo SET waits_for_analysis = true WHERE feature_id = @FeatureId", new { feature.FeatureId });
        await database.ExecuteAsync("UPDATE project SET agent_connection_id = NULL WHERE id = @ProjectId", new { feature.ProjectId });

        await ReleaseAsync(feature);

        (await RowAsync(database, feature.FeatureId))!.Message.ShouldBeNull();
        (await SessionsAsync(database, feature.ProjectId)).ShouldBe(1);
    }

    [Test]
    public async Task SaveAnalysis_WhenScopeIsASprint_ShouldReleaseTheSprintDemoAsBefore()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, _) = await DemoRunCalls.ArrangeAsync(database, Api, analysed: false);
        using var response = await DemoRunCalls.ButtonAsync(Api, sprintId);
        response.EnsureSuccessStatusCode();

        await SaveThroughTheWriterAsync(project.Id, null, sprintId);

        var itemId = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldHaveSingleItem();
        (await database.ExecuteScalarAsync<bool>("SELECT demo_waits_for_analysis FROM sprint WHERE id = @sprintId", new { sprintId })).ShouldBeFalse();
    }

    private sealed record DemoRow(Guid? ItemId, Guid? RequestedBy, string? Via, bool Asked, bool Waits, string? Message, bool Linked);

    // Runs something around the Nth readiness check, or holds every check until a number of them have arrived.
    private sealed class AroundTheCheck
    {
        private Func<Task> _write = () => Task.CompletedTask;
        private TaskCompletionSource _everyone = new();
        private int _onCheck;
        private int _checks;
        private int _holdUntil;

        public void Reset() => (_onCheck, _checks, _holdUntil, _everyone) = (0, 0, 0, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

        public void Arrange(int onCheck, Func<Task> write) => (_onCheck, _write, _checks) = (onCheck, write, 0);

        public void HoldUntil(int arrivals) => _holdUntil = arrivals;

        public async Task<bool> CheckAsync(Func<Task<bool>> check)
        {
            if (_holdUntil > 0)
            {
                var ready = await check();
                if (Interlocked.Increment(ref _checks) == _holdUntil)
                {
                    _everyone.SetResult();
                }

                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                await using var registration = limit.Token.Register(() => _everyone.TrySetCanceled());
                await _everyone.Task;
                return ready;
            }

            var number = _onCheck == 0 ? 0 : ++_checks;
            // The first check answers before the write, the second after it: the two sides of the flag being set.
            if (number == 1 && _onCheck == 1)
            {
                var before = await check();
                await _write();
                return before;
            }

            if (number == 2 && _onCheck == 2)
            {
                await _write();
            }

            return await check();
        }
    }

    private sealed class WrappedGate(FeatureDemoGate gate, AroundTheCheck around) : IFeatureDemoGate
    {
        public Task<bool> IsReadyAsync(Guid featureId, CancellationToken cancellationToken = default)
            => around.CheckAsync(() => gate.IsReadyAsync(featureId, cancellationToken));

        public Task ReleaseAsync(Guid projectId, Guid featureId, CancellationToken cancellationToken = default) => gate.ReleaseAsync(projectId, featureId, cancellationToken);
    }
}
