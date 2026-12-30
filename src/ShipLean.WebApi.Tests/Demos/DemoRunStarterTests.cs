using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.Demos.Assets;
using ShipLean.Application.Features.Demos.Prompt;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.AgentDispatch;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Demos;

// K6's start and decision over the real stores. The sprint data and the prompt are doubles (the prompt is only the upload link).
[TestFixture]
public class DemoRunStarterTests : ApiFixture
{
    private readonly UploadUrlPrompt _prompt = new();
    private BrandInspectionProbe _probe = null!;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<ISprintDemoData>();
        services.AddScoped<ISprintDemoData, SprintNamedDemoData>();
        services.RemoveAll<ISprintDemoPrompt>();
        services.AddSingleton<ISprintDemoPrompt>(_prompt);
        var real = services.Single(d => d.ServiceType == typeof(IDemoBrandSource));
        services.Remove(real);
        services.AddScoped(real.ImplementationType!);
        services.AddScoped<IDemoBrandSource>(sp => _probe = new BrandInspectionProbe(sp.GetRequiredService<NpgsqlDataSource>(), sp.GetRequiredService(real.ImplementationType!) as IDemoBrandSource ?? throw new InvalidOperationException()));
    };

    private IServiceScope NewScope() => Host.Services.CreateScope();

    private static IDemoRunStarter StarterOf(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<IDemoRunStarter>();

    private async Task<(Guid ProjectId, Guid SprintId, Guid ItemId)> NewDemoAsync(NpgsqlConnection database)
    {
        using var scope = NewScope();
        return await DemoRunArrange.NewDemoAsync(database, Api, StarterOf(scope));
    }

    private static async Task<int> TokensAsync(NpgsqlConnection database, Guid itemId, string where = "")
        => await database.ExecuteScalarAsync<int>($"SELECT count(*) FROM transfer_token WHERE work_item_id = @itemId AND kind = 'demo' {where}", new { itemId });

    private async Task<bool> UsableAsync(string token)
    {
        using var scope = NewScope();
        return await scope.ServiceProvider.GetRequiredService<ITransferTokens>().FindAsync(TransferKind.Demo, token) is not null;
    }

    private static async Task<string> DeliveredTokenAsync(NpgsqlConnection database, Guid itemId)
        => DemoRunArrange.TokenIn((await AgentDispatchArrange.DeliveriesAsync(database, itemId)).Single().Body);

    [Test]
    public async Task Item_ShouldBeBauWithNoSprintOrParent()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, sprintId, itemId) = await NewDemoAsync(database);

        var row = await database.QuerySingleAsync<(string Type, Guid? SprintId, Guid? ParentId, string Title)>(
            "SELECT type, sprint_id, parent_id, title FROM work_item WHERE id = @itemId", new { itemId });
        row.ShouldBe(("bau", null, null, "Sprint 23 demo"));
        (await database.ExecuteScalarAsync<Guid?>("SELECT demo_work_item_id FROM sprint WHERE id = @sprintId", new { sprintId })).ShouldBe(itemId);
    }

    [Test]
    public async Task Item_ShouldNameShipLeanInItsHistory()
    {
        await using var database = await OpenDatabaseAsync();
        var (_, _, itemId) = await NewDemoAsync(database);

        var revision = await database.QuerySingleAsync<(string? Webhook, Guid? ChangedBy)>(
            "SELECT webhook, changed_by FROM revision WHERE work_item_id = @itemId AND rev = 1", new { itemId });
        revision.ShouldBe(("ShipLean sprint demo", null));
    }

    [Test]
    public async Task Item_WhenConcurrent_ShouldMakeOne()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var sprintId = await DemoRunArrange.NewSprintAsync(database, arranged.Project.Id);
        var barrier = new TaskCompletionSource();

        var racers = Enumerable.Range(0, 6).Select(_ => Task.Run(async () =>
        {
            await barrier.Task;
            using var scope = NewScope();
            return await StarterOf(scope).GetOrCreateItemAsync(arranged.Project.Id, sprintId, "Sprint 23", CancellationToken.None);
        })).ToList();
        barrier.SetResult();
        var ids = await Task.WhenAll(racers);

        ids.Distinct().ShouldHaveSingleItem();
        (await database.ExecuteScalarAsync<int>("SELECT count(*) FROM work_item WHERE project_id = @id AND type = 'bau'", new { id = arranged.Project.Id })).ShouldBe(1);
    }

    [Test]
    [CancelAfter(90_000)]
    public async Task Item_WhenCreating_ShouldTakeNoSprintRowLockAcrossTheStore()
    {
        await using var database = await OpenDatabaseAsync();
        for (var round = 0; round < 4; round++)
        {
            var (rolling, toSprint, toBacklog) = await SprintRolloverSupport.ArrangeEndedSprintAsync(database, $"Rolling {round}");
            var demoSprint = await DemoRunArrange.NewSprintAsync(database, SeedIds.Projects.Ship, $"Demo sprint {round}");
            var barrier = new TaskCompletionSource();
            var creating = Task.Run(async () =>
            {
                await barrier.Task;
                using var scope = NewScope();
                await StarterOf(scope).GetOrCreateItemAsync(SeedIds.Projects.Ship, demoSprint, $"Demo sprint {round}", CancellationToken.None);
            });
            var rolling2 = Task.Run(async () =>
            {
                await barrier.Task;
                return await Api.PostJsonAsync($"api/sprints/{rolling}/rollover", new ShipLean.Contracts.Sprints.RolloverRequest([new(toSprint, null), new(toBacklog, null)]));
            });
            barrier.SetResult();

            await creating;
            using var response = await rolling2;
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            (await database.ExecuteScalarAsync<Guid?>("SELECT demo_work_item_id FROM sprint WHERE id = @demoSprint", new { demoSprint })).ShouldNotBeNull();
        }
    }

    [Test]
    public async Task Session_ShouldIssueOneTokenAndSetTheRequestedFields()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        using var scope = NewScope();

        var outcome = await StarterOf(scope).StartSessionAsync(DemoRunArrange.Request(projectId, sprintId, itemId), CancellationToken.None);

        outcome.SessionId.ShouldNotBeNull();
        (await TokensAsync(database, itemId)).ShouldBe(1);
        (await UsableAsync(await DeliveredTokenAsync(database, itemId))).ShouldBeTrue();
        var sprint = await database.QuerySingleAsync<(Guid? By, string? Via, DateTimeOffset? At, DateTimeOffset? Expires, string? Blocked)>(
            "SELECT demo_requested_by, demo_requested_via, demo_requested_at, demo_upload_expires_at, demo_blocked_message FROM sprint WHERE id = @sprintId", new { sprintId });
        sprint.By.ShouldBe(SeedIds.Users.Joel);
        sprint.Via.ShouldBe("button");
        sprint.At.ShouldNotBeNull();
        sprint.Blocked.ShouldBeNull();
        var tokenExpires = await database.ExecuteScalarAsync<DateTimeOffset>("SELECT expires_at FROM transfer_token WHERE work_item_id = @itemId AND kind = 'demo'", new { itemId });
        sprint.Expires.ShouldBe(tokenExpires);
        (tokenExpires - sprint.At.Value).ShouldBeGreaterThan(TimeSpan.FromHours(23));
    }

    // C1: a sprint-demo session is stored as mode 'demo' (the CHECK must accept it) and its created body tells the relay so.
    [Test]
    public async Task StartSession_WhenButton_ShouldStoreDemoModeAndSendShipleanModeDemo()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        using var scope = NewScope();

        var outcome = await StarterOf(scope).StartSessionAsync(DemoRunArrange.Request(projectId, sprintId, itemId), CancellationToken.None);

        (await database.ExecuteScalarAsync<string>("SELECT mode FROM agent_session WHERE id = @id", new { id = outcome.SessionId })).ShouldBe("demo");
        var delivery = (await AgentDispatchArrange.DeliveriesAsync(database, itemId)).ShouldHaveSingleItem();
        delivery.Status.ShouldBe("pending");
        var body = System.Text.Json.Nodes.JsonNode.Parse(delivery.Body)!.AsObject();
        body["shipleanMode"]!.GetValue<string>().ShouldBe("demo");
        body.ContainsKey("shipleanRepository").ShouldBeFalse();
    }

    // C4: a ShipLean-started session reads the session channel.
    [Test]
    public async Task StartSession_WhenButton_ShouldRenderSessionChannel()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        using var scope = NewScope();

        await StarterOf(scope).StartSessionAsync(DemoRunArrange.Request(projectId, sprintId, itemId), CancellationToken.None);

        _prompt.LastChannel.ShouldBe(DemoPromptChannel.Session);
    }

    // C4: the create_sprint_demo hand-over reads the handover channel.
    [Test]
    public async Task HandOver_WhenMcp_ShouldRenderHandoverChannel()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        using var scope = NewScope();

        await StarterOf(scope).HandOverAsync(DemoRunArrange.Request(projectId, sprintId, itemId, "mcp"), CancellationToken.None);

        _prompt.LastChannel.ShouldBe(DemoPromptChannel.Handover);
    }

    [Test]
    public async Task Session_WhenLost_ShouldIssueNothingAndWriteNothing()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        using var scope = NewScope();
        await scope.ServiceProvider.GetRequiredService<AgentSessionStarter>().StartAsync(itemId, SeedIds.Users.Joel, null, null, CancellationToken.None);

        var outcome = await StarterOf(scope).StartSessionAsync(DemoRunArrange.Request(projectId, sprintId, itemId), CancellationToken.None);

        outcome.Block.ShouldBe(AgentStartBlock.LiveSession);
        (await TokensAsync(database, itemId)).ShouldBe(0);
        (await database.ExecuteScalarAsync<DateTimeOffset?>("SELECT demo_requested_at FROM sprint WHERE id = @sprintId", new { sprintId })).ShouldBeNull();
        (await database.ExecuteScalarAsync<DateTimeOffset?>("SELECT demo_upload_expires_at FROM sprint WHERE id = @sprintId", new { sprintId })).ShouldBeNull();
    }

    [Test]
    public async Task StartSession_WhenBlocked_ShouldRecordNoServing()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        using var scope = NewScope();
        await scope.ServiceProvider.GetRequiredService<AgentSessionStarter>().StartAsync(itemId, SeedIds.Users.Joel, null, null, CancellationToken.None);

        var outcome = await StarterOf(scope).StartSessionAsync(DemoRunArrange.Request(projectId, sprintId, itemId), CancellationToken.None);

        outcome.Block.ShouldBe(AgentStartBlock.LiveSession);
        (await database.ExecuteScalarAsync<int>(
            "SELECT count(*)::int FROM prompt_serving WHERE project_id = @projectId AND prompt = @prompt", new { projectId, prompt = PromptKeys.ToWire(PromptKey.SprintDemo) }))
            .ShouldBe(0);
    }

    [Test]
    public async Task Session_ShouldRevokeTheOldLinks()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        using var scope = NewScope();
        var old = await StarterOf(scope).HandOverAsync(DemoRunArrange.Request(projectId, sprintId, itemId, "mcp"), CancellationToken.None);
        var oldToken = DemoRunArrange.TokenIn(old.UploadUrl);
        (await UsableAsync(oldToken)).ShouldBeTrue();

        var outcome = await StarterOf(scope).StartSessionAsync(DemoRunArrange.Request(projectId, sprintId, itemId), CancellationToken.None);

        outcome.SessionId.ShouldNotBeNull();
        (await UsableAsync(oldToken)).ShouldBeFalse();
        (await UsableAsync(await DeliveredTokenAsync(database, itemId))).ShouldBeTrue();
        (await TokensAsync(database, itemId, "AND revoked_at IS NULL")).ShouldBe(1);
    }

    [Test]
    public async Task Session_WhenPromptFails_ShouldLeaveTheOldLinkLiveAndNoNewToken()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        using var scope = NewScope();
        var old = await StarterOf(scope).HandOverAsync(DemoRunArrange.Request(projectId, sprintId, itemId, "mcp"), CancellationToken.None);
        var oldToken = DemoRunArrange.TokenIn(old.UploadUrl);

        _prompt.Fail = true;
        try
        {
            await Should.ThrowAsync<InvalidOperationException>(() => StarterOf(scope).StartSessionAsync(DemoRunArrange.Request(projectId, sprintId, itemId), CancellationToken.None));
        }
        finally
        {
            _prompt.Fail = false;
        }

        (await UsableAsync(oldToken)).ShouldBeTrue();
        (await TokensAsync(database, itemId)).ShouldBe(1);
        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldBeEmpty();
        (await database.ExecuteScalarAsync<string>("SELECT demo_requested_via FROM sprint WHERE id = @sprintId", new { sprintId })).ShouldBe("mcp");
    }

    [Test]
    public async Task HandOver_WhenLiveSession_ShouldConflictAndKeepTheLink()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        using var scope = NewScope();
        await StarterOf(scope).StartSessionAsync(DemoRunArrange.Request(projectId, sprintId, itemId), CancellationToken.None);
        var sessionToken = await DeliveredTokenAsync(database, itemId);

        var failure = await Should.ThrowAsync<ApiException>(() => StarterOf(scope).HandOverAsync(DemoRunArrange.Request(projectId, sprintId, itemId, "mcp"), CancellationToken.None));

        failure.Code.ShouldBe(ApiErrorCodes.Conflict);
        (await UsableAsync(sessionToken)).ShouldBeTrue();
        (await TokensAsync(database, itemId)).ShouldBe(1);
    }

    [Test]
    public async Task HandOver_ShouldStartNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        using var scope = NewScope();

        var handover = await StarterOf(scope).HandOverAsync(DemoRunArrange.Request(projectId, sprintId, itemId, "mcp"), CancellationToken.None);

        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldBeEmpty();
        (await UsableAsync(DemoRunArrange.TokenIn(handover.UploadUrl))).ShouldBeTrue();
        // The stub renders only the link; the built-in's file list follows it.
        var instructions = handover.Instructions.Split("\n\n## Files\n\n");
        instructions.Length.ShouldBe(2);
        instructions[0].ShouldBe($"Upload to {handover.UploadUrl}");
        (await database.ExecuteScalarAsync<string>("SELECT demo_requested_via FROM sprint WHERE id = @sprintId", new { sprintId })).ShouldBe("mcp");
    }

    [Test]
    public async Task HandOver_WhenTheItemIsLockedBySomeoneElse_ShouldWaitForTheItemLock()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        var settings = new NpgsqlConnectionStringBuilder(ConnectionString) { Options = "-c lock_timeout=500ms" };
        await using var shortTimeout = NpgsqlDataSource.Create(settings);
        using var scope = NewScope();
        var services = scope.ServiceProvider;
        var starter = new DemoRunStarter(
            shortTimeout, services.GetRequiredService<IWorkItemStore>(), services.GetRequiredService<AgentSessionStarter>(),
            services.GetRequiredService<ISprintDemoData>(), services.GetRequiredService<ISprintDemoPrompt>(), services.GetRequiredService<IPromptResolver>(), services.GetRequiredService<DemoPromptFileSettings>(), services.GetRequiredService<IDemoBrandSource>(), services.GetRequiredService<DemoAssetPromptSource>(),
            services.GetRequiredService<ITransferTokens>(), services.GetRequiredService<IProjectEvents>(), services.GetRequiredService<AttachmentLimits>(), TimeProvider.System);
        await using var holder = await OpenDatabaseAsync();
        await using var holding = await holder.BeginTransactionAsync();
        await holder.ExecuteAsync("SELECT id FROM work_item WHERE id = @itemId FOR NO KEY UPDATE", new { itemId }, holding);

        var blocked = await Should.ThrowAsync<PostgresException>(() => starter.HandOverAsync(DemoRunArrange.Request(projectId, sprintId, itemId, "mcp"), CancellationToken.None));
        await holding.RollbackAsync();
        var handover = await starter.HandOverAsync(DemoRunArrange.Request(projectId, sprintId, itemId, "mcp"), CancellationToken.None);

        blocked.SqlState.ShouldBe(PostgresErrorCodes.LockNotAvailable);
        (await TokensAsync(database, itemId, "AND revoked_at IS NULL")).ShouldBe(1);
        (await UsableAsync(DemoRunArrange.TokenIn(handover.UploadUrl))).ShouldBeTrue();
    }

    [Test]
    public async Task HandOver_WhenTheDecisionRollsBack_ShouldRecordNoServing()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        var settings = new NpgsqlConnectionStringBuilder(ConnectionString) { Options = "-c lock_timeout=500ms" };
        await using var shortTimeout = NpgsqlDataSource.Create(settings);
        using var scope = NewScope();
        var services = scope.ServiceProvider;
        var starter = new DemoRunStarter(
            shortTimeout, services.GetRequiredService<IWorkItemStore>(), services.GetRequiredService<AgentSessionStarter>(),
            services.GetRequiredService<ISprintDemoData>(), services.GetRequiredService<ISprintDemoPrompt>(), services.GetRequiredService<IPromptResolver>(), services.GetRequiredService<DemoPromptFileSettings>(), services.GetRequiredService<IDemoBrandSource>(), services.GetRequiredService<DemoAssetPromptSource>(),
            services.GetRequiredService<ITransferTokens>(), services.GetRequiredService<IProjectEvents>(), services.GetRequiredService<AttachmentLimits>(), TimeProvider.System);
        await using var holder = await OpenDatabaseAsync();
        await using var holding = await holder.BeginTransactionAsync();
        await holder.ExecuteAsync("SELECT id FROM work_item WHERE id = @itemId FOR NO KEY UPDATE", new { itemId }, holding);

        await Should.ThrowAsync<PostgresException>(() => starter.HandOverAsync(DemoRunArrange.Request(projectId, sprintId, itemId, "mcp"), CancellationToken.None));
        await holding.RollbackAsync();

        (await database.ExecuteScalarAsync<int>(
            "SELECT count(*)::int FROM prompt_serving WHERE project_id = @projectId AND prompt = @prompt", new { projectId, prompt = PromptKeys.ToWire(PromptKey.SprintDemo) }))
            .ShouldBe(0);
    }

    [Test]
    public async Task HandOver_WhenConcurrent_ShouldLeaveOneLiveToken()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        var barrier = new TaskCompletionSource();

        var racers = Enumerable.Range(0, 6).Select(_ => Task.Run(async () =>
        {
            await barrier.Task;
            using var scope = NewScope();
            return await StarterOf(scope).HandOverAsync(DemoRunArrange.Request(projectId, sprintId, itemId, "mcp"), CancellationToken.None);
        })).ToList();
        barrier.SetResult();
        var handovers = await Task.WhenAll(racers);

        (await TokensAsync(database, itemId, "AND revoked_at IS NULL")).ShouldBe(1);
        var usable = 0;
        foreach (var handover in handovers)
        {
            usable += await UsableAsync(DemoRunArrange.TokenIn(handover.UploadUrl)) ? 1 : 0;
        }

        usable.ShouldBe(1);
        (await AgentDispatchArrange.SessionsAsync(database, itemId)).ShouldBeEmpty();
    }

    [Test]
    public async Task Decision_ShouldPublishSprintDemoChangedAfterTheCommit()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        var events = new RecordedDemoEvents(Host.Services.GetRequiredService<NpgsqlDataSource>());
        using var scope = NewScope();
        var services = scope.ServiceProvider;
        var starter = new DemoRunStarter(
            services.GetRequiredService<NpgsqlDataSource>(), services.GetRequiredService<IWorkItemStore>(), services.GetRequiredService<AgentSessionStarter>(),
            services.GetRequiredService<ISprintDemoData>(), services.GetRequiredService<ISprintDemoPrompt>(), services.GetRequiredService<IPromptResolver>(), services.GetRequiredService<DemoPromptFileSettings>(), services.GetRequiredService<IDemoBrandSource>(), services.GetRequiredService<DemoAssetPromptSource>(),
            services.GetRequiredService<ITransferTokens>(), events, services.GetRequiredService<AttachmentLimits>(), TimeProvider.System);

        await starter.HandOverAsync(DemoRunArrange.Request(projectId, sprintId, itemId, "mcp"), CancellationToken.None);

        events.TokenVisibleAtPublish.ShouldBe(true);
    }

    // SHIP-2679 C6: a sprint demo's prompt lists the project's assets, each with a 24 hour link made on the run's transaction.
    private static string TokenOf(string url) => Uri.UnescapeDataString(url[(url.IndexOf("token=", StringComparison.Ordinal) + "token=".Length)..]);

    private static async Task<int> AssetTokensAsync(NpgsqlConnection database, Guid projectId, params Guid[] attachmentIds)
        => await database.ExecuteScalarAsync<int>(
            "SELECT count(*)::int FROM transfer_token WHERE project_id = @projectId AND kind = 'demoAsset' AND (cardinality(@attachmentIds) = 0 OR attachment_id = ANY(@attachmentIds))",
            new { projectId, attachmentIds });

    private async Task RunAsync(IServiceScope scope, DemoRunRequest request, bool session)
    {
        if (session)
        {
            (await StarterOf(scope).StartSessionAsync(request, CancellationToken.None)).SessionId.ShouldNotBeNull();
        }
        else
        {
            await StarterOf(scope).HandOverAsync(request with { Via = "mcp" }, CancellationToken.None);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Run_WithAssets_ShouldHandOverLinksThatFindTheRightFiles(bool session)
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        var blobs = Host.Services.GetRequiredService<IBlobStore>();
        var voice = await new DemoAssetBuilder(projectId).WithName("Narrator voice").OfKind(DemoAssetKind.Voice).WithNote("For anna.").WithFile("narrator.safetensors", "application/octet-stream", [9, 8, 7]).InsertAsync(database, blobs);
        var music = await new DemoAssetBuilder(projectId).WithName("Cinematic Build").OfKind(DemoAssetKind.Music).WithNote("Suits sprint demos.").WithSource("A library").WithFile("build.mp3", "audio/mpeg", [1, 2, 3, 4]).InsertAsync(database, blobs);
        var image = await new DemoAssetBuilder(projectId).WithName("Wide").OfKind(DemoAssetKind.Image).WithFile("wide.png", "image/png", [5, 6]).InsertAsync(database, blobs);
        var removed = await new DemoAssetBuilder(projectId).WithName("Gone").OfKind(DemoAssetKind.Music).WithNote("Old.").Removed().InsertAsync(database, blobs);
        var bare = await new DemoAssetBuilder(projectId).WithName("Spoken").OfKind(DemoAssetKind.Voice).WithFile("spoken.safetensors", "application/octet-stream", [1]).InsertAsync(database, blobs);
        using var scope = NewScope();

        var request = DemoRunArrange.Request(projectId, sprintId, itemId);
        await RunAsync(scope, request, session);

        var listed = _prompt.LastAssets.ShouldNotBeNull();
        listed.Assets.Select(a => a.Name).ShouldBe(["Narrator voice", "Cinematic Build", "Wide"]);
        listed.Assets.Select(a => a.LocalName).ShouldBe(["asset-1.safetensors", "asset-2.mp3", "asset-3.png"]);
        listed.NotListed.ShouldBe(0);
        (listed.ExpiresAt - TimeProvider.System.GetUtcNow()).ShouldBeGreaterThan(TimeSpan.FromHours(23));
        var expected = new[] { voice, music, image };
        var bytes = new[] { new byte[] { 9, 8, 7 }, [1, 2, 3, 4], [5, 6] };
        for (var i = 0; i < expected.Length; i++)
        {
            listed.Assets[i].Url.ShouldStartWith("https://planner.example.com/api/downloads/demo-asset?token=");
            var grant = await scope.ServiceProvider.GetRequiredService<IProjectTransferTokens>().FindAsync(ProjectTransferKind.DemoAsset, TokenOf(listed.Assets[i].Url));
            grant.ShouldNotBeNull();
            grant.AttachmentId.ShouldBe(expected[i].AttachmentId);
            grant.ProjectId.ShouldBe(projectId);
            grant.UserId.ShouldBe(request.UserId);
            grant.AgentStamp.ShouldBe(request.AgentStamp);
            TokenOf(listed.Assets[i].Url).Length.ShouldBe(43);
            var content = await scope.ServiceProvider.GetRequiredService<IDemoAssetFiles>().OpenExactAsync(projectId, grant.AttachmentId!.Value);
            await using var stream = content.Content;
            using var copy = new MemoryStream();
            await stream.CopyToAsync(copy);
            copy.ToArray().ShouldBe(bytes[i]);
        }

        (await AssetTokensAsync(database, projectId)).ShouldBe(3);
        (await AssetTokensAsync(database, projectId, removed.AttachmentId, bare.AttachmentId)).ShouldBe(0);
    }

    [Test]
    public async Task Run_WithNoAssets_ShouldListNoneAndIssueNoAssetLink()
    {
        await using var database = await OpenDatabaseAsync();
        var (withProjectId, withSprintId, withItemId) = await NewDemoAsync(database);
        await new DemoAssetBuilder(withProjectId).WithName("Build").OfKind(DemoAssetKind.Music).WithNote("Suits sprint demos.").InsertAsync(database, Host.Services.GetRequiredService<IBlobStore>());
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        using var scope = NewScope();
        await RunAsync(scope, DemoRunArrange.Request(withProjectId, withSprintId, withItemId), session: true);
        _prompt.LastAssets.ShouldNotBeNull().Assets.ShouldHaveSingleItem();
        (await AssetTokensAsync(database, withProjectId)).ShouldBe(1);

        await RunAsync(scope, DemoRunArrange.Request(projectId, sprintId, itemId), session: true);

        _prompt.LastAssets.ShouldBeNull();
        (await AssetTokensAsync(database, projectId)).ShouldBe(0);
    }

    [Test]
    public async Task Session_WhenTheDemoRollsBack_ShouldLeaveNoAssetLink()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        await new DemoAssetBuilder(projectId).WithName("Build").OfKind(DemoAssetKind.Music).WithNote("Suits sprint demos.").InsertAsync(database, Host.Services.GetRequiredService<IBlobStore>());
        using var scope = NewScope();

        _prompt.Fail = true;
        try
        {
            await Should.ThrowAsync<InvalidOperationException>(() => StarterOf(scope).StartSessionAsync(DemoRunArrange.Request(projectId, sprintId, itemId), CancellationToken.None));
        }
        finally
        {
            _prompt.Fail = false;
        }

        _prompt.LastAssets.ShouldNotBeNull().Assets.ShouldHaveSingleItem();
        (await AssetTokensAsync(database, projectId)).ShouldBe(0);

        await RunAsync(scope, DemoRunArrange.Request(projectId, sprintId, itemId), session: true);

        (await AssetTokensAsync(database, projectId)).ShouldBe(1);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Run_WithSixtyLongAssets_ShouldStopAtTheLimitCountTheRestAndLinkOnlyTheListed(bool session)
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        var blobs = Host.Services.GetRequiredService<IBlobStore>();
        var attachments = new Dictionary<string, Guid>();
        for (var i = 0; i < 60; i++)
        {
            var name = $"Long {i:00} " + new string('n', 100);
            var (_, attachmentId) = await new DemoAssetBuilder(projectId).WithName(name).OfKind(DemoAssetKind.Image).WithNote(new string('t', 500)).WithSource(new string('s', 300)).WithFile($"f{i}.png", "image/png", [1]).InsertAsync(database, blobs);
            attachments[name] = attachmentId;
        }

        using var scope = NewScope();

        await RunAsync(scope, DemoRunArrange.Request(projectId, sprintId, itemId), session);

        var listed = _prompt.LastAssets.ShouldNotBeNull();
        listed.Assets.Count.ShouldBeInRange(1, 59);
        (listed.Assets.Count + listed.NotListed).ShouldBe(60);
        var linked = listed.Assets.Select(a => attachments[a.Name]).ToArray();
        (await AssetTokensAsync(database, projectId)).ShouldBe(listed.Assets.Count);
        (await AssetTokensAsync(database, projectId, linked)).ShouldBe(listed.Assets.Count);
        (await AssetTokensAsync(database, projectId, [.. attachments.Values.Except(linked)])).ShouldBe(0);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Run_WhenAnotherProjectHasAssets_ShouldSeeNothingOfThem(bool session)
    {
        await using var database = await OpenDatabaseAsync();
        var (otherProjectId, otherSprintId, otherItemId) = await NewDemoAsync(database);
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        var theirs = await new DemoAssetBuilder(otherProjectId).WithName("Theirs").OfKind(DemoAssetKind.Music).WithNote("Suits sprint demos.").InsertAsync(database, Host.Services.GetRequiredService<IBlobStore>());
        using var scope = NewScope();
        await RunAsync(scope, DemoRunArrange.Request(otherProjectId, otherSprintId, otherItemId), session);
        _prompt.LastAssets.ShouldNotBeNull().Assets.Select(a => a.Name).ShouldBe(["Theirs"]);
        (await AssetTokensAsync(database, otherProjectId, theirs.AttachmentId)).ShouldBe(1);

        await RunAsync(scope, DemoRunArrange.Request(projectId, sprintId, itemId), session);

        _prompt.LastAssets.ShouldBeNull();
        (await AssetTokensAsync(database, projectId)).ShouldBe(0);
        (await AssetTokensAsync(database, otherProjectId)).ShouldBe(1);
        var failure = await Should.ThrowAsync<ApiException>(() => scope.ServiceProvider.GetRequiredService<IDemoAssetFiles>().OpenExactAsync(projectId, theirs.AttachmentId));
        failure.Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Start_ShouldInspectTheBrandBeforeTheTransaction()
    {
        await using var database = await OpenDatabaseAsync();
        var (projectId, sprintId, itemId) = await NewDemoAsync(database);
        using var scope = NewScope();

        await StarterOf(scope).HandOverAsync(DemoRunArrange.Request(projectId, sprintId, itemId, "mcp"), CancellationToken.None);
        await StarterOf(scope).StartSessionAsync(DemoRunArrange.Request(projectId, sprintId, itemId), CancellationToken.None);

        _probe.TransactionOpen.Count.ShouldBeGreaterThanOrEqualTo(2);
        _probe.TransactionOpen.ShouldAllBe(open => !open);
    }
}
