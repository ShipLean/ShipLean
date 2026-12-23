using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Retros;
using ShipLean.Contracts.Retros.Decide;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Retros;

namespace ShipLean.WebApi.Tests.Retros.People;

// Contract C8: points added to an action item a person made by hand, which has no retro_action row until then.
public sealed class HandMadeActionTests : RetroPeopleFixture
{
    private IServiceScope? _scope;

    private IServiceProvider Services => (_scope ??= Host.Services.CreateScope()).ServiceProvider;

    private IRetroDecisionWrites Writes => Services.GetRequiredService<IRetroDecisionWrites>();

    private static RetroActor Actor => new(SeedIds.Users.Joel, null);

    [TearDown]
    public void DisposeScope()
    {
        _scope?.Dispose();
        _scope = null;
    }

    [Test]
    public async Task AddPoints_WhenActionWasMadeByHand_ShouldGiveItARetroRowWithTheFixType()
    {
        await using var world = await World.CreateAsync(await OpenDatabaseAsync());
        var item = await world.ItemAsync("action", inSprint: false);
        var before = await ItemAsync(world, item);
        var point = await PointAsync(world, await world.Seed.ThemeAsync("Slow CI"));

        var detail = await Writes.AddPointsAsync(new RetroActionAddDraft(item, world.Project.Id, [point], RetroFixType.Test), Actor);

        detail.Points.Select(added => added.Id).ShouldBe([point]);
        var row = await world.Connection.QuerySingleAsync<(Guid Project, Guid? Theme, Guid? Sprint, string FixType)>(
            "SELECT project_id AS Project, theme_id AS Theme, raised_sprint_id AS Sprint, fix_type AS FixType FROM retro_action WHERE work_item_id = @item", new { item });
        row.ShouldBe((world.Project.Id, null, null, "test"));
        (await ItemAsync(world, item)).ShouldBe(before);
    }

    [Test]
    public async Task AddPoints_WhenActionHasARow_ShouldKeepItsFixType()
    {
        await using var world = await World.CreateAsync(await OpenDatabaseAsync());
        var item = await world.ItemAsync("action", inSprint: false);
        await world.Seed.ActionAsync(new RetroSeedAction(item, FixType: RetroFixType.Skill));

        await Writes.AddPointsAsync(new RetroActionAddDraft(item, world.Project.Id, [await PointAsync(world)], RetroFixType.Guide), Actor);

        (await world.Connection.QuerySingleAsync<string>("SELECT fix_type FROM retro_action WHERE work_item_id = @item", new { item })).ShouldBe("skill");
    }

    [Test]
    public async Task AddPoints_WhenHandMadeActionIsRemoved_ShouldBeValidation()
    {
        await using var world = await World.CreateAsync(await OpenDatabaseAsync());
        var item = await new WorkItemBuilder(world.Project.Id).WithType("action").WithStateNamed("Removed").InsertAsync(world.Connection);
        var point = await PointAsync(world);

        var error = await Should.ThrowAsync<ApiException>(() => Writes.AddPointsAsync(new RetroActionAddDraft(item, world.Project.Id, [point], RetroFixType.Test), Actor));

        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, "workItemId"));
        (await RowCountAsync(world, item)).ShouldBe(0);
    }

    [Test]
    public async Task Preview_WhenExistingWasMadeByHand_ShouldListItUnderWouldAdd()
    {
        await using var world = await World.CreateAsync(await OpenDatabaseAsync());
        var item = await world.ItemAsync("action", inSprint: false);
        var plan = new DecidePlan(
            new DecideScope(null, world.Sprint, null, null), [new DecidePlanAction("Cache the build", RetroFixType.Skill, [await PointAsync(world)], null, item)], [], [], []);

        var preview = await Services.GetRequiredService<IRetroDecidePlanner>().PreviewAsync(world.Project.Id, plan, CancellationToken.None);

        var line = preview.WouldAdd.Single();
        (line.Existing, line.Covers).ShouldBe(((await ItemAsync(world, item)).Key, 1));
        (await RowCountAsync(world, item)).ShouldBe(0);
    }

    [Test]
    public async Task UpdateAction_WhenActionHasNoRow_ShouldBeValidation()
    {
        await using var world = await World.CreateAsync(await OpenDatabaseAsync());
        var item = await world.ItemAsync("action", inSprint: false);

        var error = await Should.ThrowAsync<ApiException>(() => Writes.UpdateActionAsync(item, new RetroActionPut(RetroFixType.Skill, null, null), Actor));

        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, "workItemId"));
        (await RowCountAsync(world, item)).ShouldBe(0);
    }

    private static async Task<Guid> PointAsync(World world, Guid? theme = null)
        => await world.Seed.PointAsync(await world.AgentRetroAsync(), new RetroSeedPoint(RetroCategory.Improve, "A point.", ThemeId: theme));

    private static Task<(string Key, string? Description, int Priority, string Tags, int Revision)> ItemAsync(World world, Guid id)
        => world.Connection.QuerySingleAsync<(string, string?, int, string, int)>(
            "SELECT key, description, priority::int, array_to_string(tags, ','), revision::int FROM work_item WHERE id = @id", new { id });

    private static Task<int> RowCountAsync(World world, Guid item)
        => world.Connection.QuerySingleAsync<int>("SELECT count(*)::int FROM retro_action WHERE work_item_id = @item", new { item });
}
