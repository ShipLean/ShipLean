using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Retros;
using ShipLean.Contracts.Retros.Decide;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Retros;

namespace ShipLean.WebApi.Tests.Retros.People;

// Contracts C6, C8 and C9: action items made on, and points added to, another project's backlog. In each test the points are
// logged in one project and the action items live in the other.
public sealed class CrossProjectActionWritesTests : RetroPeopleFixture
{
    private const string LinkFailureTrigger =
        """
        CREATE FUNCTION retro_link_failure() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN
          IF EXISTS (SELECT 1 FROM work_item WHERE id = NEW.work_item_id AND title = 'Link failure') THEN
            RAISE EXCEPTION 'linking failed';
          END IF;
          RETURN NEW; END $$;
        CREATE TRIGGER retro_link_failure BEFORE INSERT ON retro_action FOR EACH ROW EXECUTE FUNCTION retro_link_failure();
        """;

    private static int _keys;

    private IServiceScope? _scope;

    private IServiceProvider Services => (_scope ??= Host.Services.CreateScope()).ServiceProvider;

    private IRetroDecisionWrites Writes => Services.GetRequiredService<IRetroDecisionWrites>();

    private IRetroDecidePlanner Planner => Services.GetRequiredService<IRetroDecidePlanner>();

    private static RetroActor Actor => new(SeedIds.Users.Joel, null);

    [TearDown]
    public void DisposeScope()
    {
        _scope?.Dispose();
        _scope = null;
    }

    [Test]
    public async Task Apply_WhenActionsProjectDiffers_ShouldCreateTheItemThereWithoutThemeOrRaisedSprint()
    {
        await using var points = await ProjectAsync();
        await using var backlog = await ProjectAsync();
        var theme = await points.Seed.ThemeAsync("Slow CI");
        var point = await PointAsync(points, theme);
        var request = Plan(points, backlog, new DecidePlanAction("Cache the build", RetroFixType.Skill, [point], "Slow CI", null));

        var preview = await Planner.PreviewAsync(points.Project.Id, request, CancellationToken.None);
        // The apply is given a theme the preview would never hold: it is dropped whatever the plan says.
        var applied = await Planner.ApplyAsync(points.Project.Id, request, Actor, CancellationToken.None);

        preview.WouldCreate.Single().Theme.ShouldBeNull();
        preview.Plan.Actions.Single().Theme.ShouldBeNull();
        preview.Plan.ActionsProjectId.ShouldBe(backlog.Project.Id);
        applied.WouldCreate.Single().Theme.ShouldBeNull();
        var row = await backlog.Connection.QuerySingleAsync<(Guid ItemProject, Guid RowProject, Guid? Theme, Guid? Sprint, string Key)>(
            """
            SELECT w.project_id AS ItemProject, ra.project_id AS RowProject, ra.theme_id AS Theme, ra.raised_sprint_id AS Sprint, w.key AS Key
            FROM retro_action ra JOIN work_item w ON w.id = ra.work_item_id JOIN retro_action_point rap ON rap.work_item_id = w.id
            WHERE rap.point_id = @point
            """, new { point });
        (row.ItemProject, row.RowProject, row.Theme, row.Sprint).ShouldBe((backlog.Project.Id, backlog.Project.Id, null, null));
        applied.Created.ShouldBe([row.Key]);
    }

    [Test]
    public async Task Apply_WhenActionsProjectDiffers_ShouldMarkThePointsActioned()
    {
        await using var points = await ProjectAsync();
        await using var backlog = await ProjectAsync();
        var retro = await points.AgentRetroAsync();
        var first = await points.Seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.Improve, "One."));
        var second = await points.Seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, "Two."));

        var applied = await Planner.ApplyAsync(points.Project.Id, Plan(points, backlog, Action("Cache the build", first, second)), Actor, CancellationToken.None);

        applied.LeftUndecided.ShouldBe(0);
        var cards = await Services.GetRequiredService<IRetroCards>().LoadAsync([retro], CancellationToken.None);
        cards.Single().Points.Select(point => point.Decision).ShouldBe([RetroDecision.Actioned, RetroDecision.Actioned]);
    }

    [Test]
    public async Task Apply_WhenActionsProjectDiffers_ShouldMakeNoThemeInEitherProject()
    {
        await using var points = await ProjectAsync();
        await using var backlog = await ProjectAsync();
        var point = await PointAsync(points);
        var request = Plan(points, backlog, new DecidePlanAction("Cache the build", RetroFixType.Skill, [point], "Brand new", null));

        var applied = await Planner.ApplyAsync(points.Project.Id, request, Actor, CancellationToken.None);

        applied.Created.Count.ShouldBe(1);
        (await points.Connection.QueryAsync<string>("SELECT name FROM retro_theme WHERE project_id = ANY(@ids)", new { ids = new[] { points.Project.Id, backlog.Project.Id } }))
            .ShouldBeEmpty();
    }

    [Test]
    public async Task Preview_WhenActionsProjectDiffers_ShouldFindDuplicatesInTheActionsProject()
    {
        await using var points = await ProjectAsync();
        await using var backlog = await ProjectAsync();
        await OpenActionAsync(points, "Cache the build output");
        var there = await OpenActionAsync(backlog, "Cache the build layers");

        var preview = await Planner.PreviewAsync(points.Project.Id, Plan(points, backlog, Action("Cache the build", await PointAsync(points))), CancellationToken.None);

        preview.WouldCreate.Single().PossibleDuplicates.Select(duplicate => duplicate.Id).ShouldBe([there]);
    }

    [Test]
    public async Task Apply_WhenAPointIsTakenSincePreview_ShouldSkipItAndLeaveNoLooseItem()
    {
        await using var points = await ProjectAsync();
        await using var backlog = await ProjectAsync();
        var kept = await PointAsync(points);
        var taken = await PointAsync(points);
        var alone = await PointAsync(points);
        var preview = await Planner.PreviewAsync(
            points.Project.Id, Plan(points, backlog, Action("Cache the build", kept, taken), Action("Split the job", alone)), CancellationToken.None);
        await Writes.CreateActionAsync(points.Project.Id, new RetroActionNew("Got there first", RetroFixType.Skill, [taken, alone], null, null), Actor);

        var applied = await Planner.ApplyAsync(points.Project.Id, preview.Plan, Actor, CancellationToken.None);

        applied.Skipped.Select(skip => skip.Point).ShouldBe([taken, alone]);
        applied.WouldCreate.Single().Covers.ShouldBe(1);
        (await ItemsAsync(backlog)).ShouldBe([("Cache the build", "proposed")]);
    }

    [Test]
    public async Task Create_WhenActionsProjectDiffers_ShouldPublishForBothProjects()
    {
        await using var points = await ProjectAsync();
        await using var backlog = await ProjectAsync();
        var story = await points.ItemAsync("story");
        var retro = await points.Seed.RetroAsync(new RetroSeedRetro(SeedIds.Users.Joel, RetroRole.SubAgent, story, points.Sprint, $"agent-{Guid.NewGuid():N}"));
        var point = await points.Seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.Improve, "A point."));
        using var pointsWatch = Watch(points.Project.Id);
        using var backlogWatch = Watch(backlog.Project.Id);

        await Writes.CreateActionAsync(Draft(points, backlog, "Cache the build", point), Actor);

        var there = await pointsWatch.NextAsync<RetroChanged>(_ => true);
        there.SprintIds.ShouldBe([points.Sprint]);
        there.WorkItemIds.ShouldBe([story]);
        var here = await backlogWatch.NextAsync<RetroChanged>(_ => true);
        here.SprintIds.ShouldBeEmpty();
        here.WorkItemIds.ShouldBeEmpty();
    }

    [Test]
    public async Task AddPoints_WhenPointsAreOfAnotherProject_ShouldPublishForBothProjects()
    {
        await using var points = await ProjectAsync();
        await using var backlog = await ProjectAsync();
        var item = await Writes.CreateActionAsync(backlog.Project.Id, new RetroActionNew("Cache the build", RetroFixType.Skill, [await PointAsync(backlog)], null, null), Actor);
        var point = await PointAsync(points);
        using var pointsWatch = Watch(points.Project.Id);
        using var backlogWatch = Watch(backlog.Project.Id);

        await Writes.AddPointsAsync(new RetroActionAddDraft(item.Action.WorkItemId, points.Project.Id, [point], RetroFixType.Skill), Actor);

        (await pointsWatch.NextAsync<RetroChanged>(_ => true)).SprintIds.ShouldBe([points.Sprint]);
        (await backlogWatch.NextAsync<RetroChanged>(_ => true)).SprintIds.ShouldBe([backlog.Sprint]);
    }

    [Test]
    public async Task AddPoints_WhenItemHoldsItsOwnProjectsPoints_ShouldHoldBoth()
    {
        await using var points = await ProjectAsync();
        await using var backlog = await ProjectAsync();
        var own = await PointAsync(backlog);
        var item = await Writes.CreateActionAsync(backlog.Project.Id, new RetroActionNew("Cache the build", RetroFixType.Skill, [own], null, null), Actor);
        var foreign = await PointAsync(points);

        await Writes.AddPointsAsync(new RetroActionAddDraft(item.Action.WorkItemId, points.Project.Id, [foreign], RetroFixType.Skill), Actor);

        (await backlog.Connection.QueryAsync<Guid>(
            "SELECT point_id FROM retro_action_point WHERE work_item_id = @id AND archived_at IS NULL ORDER BY position", new { id = item.Action.WorkItemId }))
            .ShouldBe([own, foreign]);
    }

    [Test]
    public async Task Create_WhenLinkingFailsUnexpectedly_ShouldRemoveTheItem()
    {
        await using var points = await ProjectAsync();
        await using var backlog = await ProjectAsync();
        var draft = Draft(points, backlog, "Link failure", await PointAsync(points));
        await points.Connection.ExecuteAsync(LinkFailureTrigger);
        try
        {
            await Should.ThrowAsync<PostgresException>(() => Writes.CreateActionAsync(draft, Actor));
        }
        finally
        {
            await points.Connection.ExecuteAsync("DROP TRIGGER IF EXISTS retro_link_failure ON retro_action; DROP FUNCTION IF EXISTS retro_link_failure();");
        }

        (await ItemsAsync(backlog)).ShouldBe([("Link failure", "removed")]);
    }

    [Test]
    public async Task Create_WhenCancelledWhileLinking_ShouldRemoveTheItem()
    {
        await using var points = await ProjectAsync();
        await using var backlog = await ProjectAsync();
        var point = await PointAsync(points);
        var draft = Draft(points, backlog, "Cancelled", point);
        using var cancel = new CancellationTokenSource();
        using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        // Holding the point's row lock stops the write inside its link transaction, after the item is made.
        await using var holder = await points.Connection.BeginTransactionAsync();
        await points.Connection.ExecuteAsync("SELECT 1 FROM retro_point WHERE id = @point FOR UPDATE", new { point }, holder);

        var create = Writes.CreateActionAsync(draft, Actor, cancel.Token);
        while (!await backlog.Connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE @pid = ANY(pg_blocking_pids(pid)))", new { pid = points.Connection.ProcessID }))
        {
            patience.Token.ThrowIfCancellationRequested();
        }

        await cancel.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => create);
        await holder.RollbackAsync();
        (await ItemsAsync(backlog)).ShouldBe([("Cancelled", "removed")]);
    }

    // Keys are renamed to ones counted up here, so the projects of a test can't draw the same one.
    private async Task<World> ProjectAsync()
    {
        var world = await World.CreateAsync(await OpenDatabaseAsync());
        var next = Interlocked.Increment(ref _keys);
        var key = $"{(char)('A' + (next / 26 / 26))}{(char)('A' + (next / 26 % 26))}{(char)('A' + (next % 26))}";
        await world.Connection.ExecuteAsync("UPDATE project SET key = @key WHERE id = @id", new { key, id = world.Project.Id });
        return world;
    }

    private static async Task<Guid> PointAsync(World world, Guid? theme = null)
        => await world.Seed.PointAsync(await world.AgentRetroAsync(), new RetroSeedPoint(RetroCategory.Improve, "A point.", ThemeId: theme));

    private static async Task<Guid> OpenActionAsync(World world, string title)
    {
        var id = await world.ItemAsync("action", inSprint: false);
        await world.Connection.ExecuteAsync("UPDATE work_item SET title = @title WHERE id = @id", new { id, title });
        await world.Seed.ActionAsync(new RetroSeedAction(id));
        return id;
    }

    private static DecidePlanAction Action(string title, params Guid[] points) => new(title, RetroFixType.Skill, points, null, null);

    private static DecidePlan Plan(World points, World backlog, params DecidePlanAction[] actions)
        => new(new DecideScope(null, points.Sprint, null, null), actions, [], [], []) { ActionsProjectId = backlog.Project.Id };

    private static RetroActionDraft Draft(World points, World backlog, string title, Guid point)
        => new(backlog.Project.Id, points.Project.Id, new RetroActionNew(title, RetroFixType.Skill, [point], null, null), null);

    private static async Task<IReadOnlyList<(string Title, string State)>> ItemsAsync(World world)
        => [.. await world.Connection.QueryAsync<(string, string)>(
            "SELECT w.title, st.category FROM work_item w JOIN state st ON st.id = w.state_id WHERE w.project_id = @project AND w.type = 'action' ORDER BY w.title",
            new { project = world.Project.Id })];
}
