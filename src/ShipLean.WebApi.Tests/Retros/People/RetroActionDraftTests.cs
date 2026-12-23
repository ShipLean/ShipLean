using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Retros;
using ShipLean.Contracts.Retros.Decide;
using ShipLean.TestSupport.Retros;

namespace ShipLean.WebApi.Tests.Retros.People;

// An action item made from a finished body: the writers as record_retro_analysis reaches them.
public sealed class RetroActionDraftTests : RetroPeopleFixture
{
    [Test]
    public async Task Create_WhenBodyGiven_ShouldStoreDescriptionCriteriaPriorityAndTagInOneRevision()
    {
        await using var world = await World.CreateAsync(await OpenDatabaseAsync());
        var point = await world.Seed.PointAsync(await world.AgentRetroAsync(), new RetroSeedPoint(RetroCategory.Improve, "A point."));
        var body = new RetroActionBody(
            "## Problem\n\nChecks run late.", ["A late check fails the build", "The brief names the check"], "Which option?", ["Move it"], "More evidence.");
        var draft = new RetroActionDraft(world.Project.Id, world.Project.Id, new RetroActionNew("Run the check first", RetroFixType.Analyzer, [point], null, null), body);

        using var scope = Host.Services.CreateScope();
        var detail = await scope.ServiceProvider.GetRequiredService<IRetroDecisionWrites>().CreateActionAsync(draft, new RetroActor(ShipLean.TestSupport.SeedIds.Users.Joel, null));

        var item = await world.Connection.QuerySingleAsync<(string Description, string Criteria, int Priority, string Tags, int Revision)>(
            "SELECT description, acceptance_criteria::text, priority::int, array_to_string(tags, ','), revision::int FROM work_item WHERE id = @id", new { id = detail.Action.WorkItemId });
        item.Description.ShouldBe(body.Description);
        item.Criteria.ShouldContain("A late check fails the build");
        item.Criteria.ShouldContain("The brief names the check");
        item.Priority.ShouldBe(3);
        item.Tags.ShouldBe("fix:analyzer");
        item.Revision.ShouldBe(1);
    }
}
