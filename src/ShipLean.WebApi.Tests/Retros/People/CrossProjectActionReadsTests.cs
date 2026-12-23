using System.Net;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Retros;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Retros;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Retros.People;

// An action item of one project holding points of another: what each viewer reads on the item and on the point's card.
// Project is the signed-in user's own; Other is the second project of each test.
public sealed class CrossProjectActionReadsTests : RetroPeopleFixture
{
    private const string PointText = "Quoted point of the other project";
    private const string ActionTitle = "Secret action item title";
    private const string SprintName = "Secret sprint name";
    private const string HiddenTitle = "Action item in another project";

    [Test]
    public async Task ActionDetail_WhenPointsAreInAnotherProjectOfMine_ShouldShowThemWithTheirProjectKey()
    {
        await using var scene = await SceneAsync(SeedIds.Users.Joel);
        var itemId = await scene.World.ItemAsync("action", inSprint: false);
        var own = await scene.World.Seed.PointAsync(await scene.World.AgentRetroAsync(), new RetroSeedPoint(RetroCategory.Improve, "Own."));
        var theirs = await scene.PointAsync(PointText);
        await scene.World.Seed.ActionAsync(new RetroSeedAction(itemId, PointIds: [own, theirs]));

        var detail = await DetailAsync(itemId);

        Ids(detail).ShouldBe([own, theirs]);
        detail.GetProperty("pointProjects").EnumerateObject().Select(entry => (entry.Name, entry.Value.GetString())).ShouldBe([(theirs.ToString(), scene.OtherKey)]);
        detail.GetProperty("hiddenPoints").GetInt32().ShouldBe(0);
        detail.GetProperty("action").GetProperty("pointCount").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task ActionDetail_WhenPointsAreInAProjectIAmNotIn_ShouldOnlyCountThem()
    {
        await using var scene = await SceneAsync(SeedIds.Users.Priya);
        var itemId = await scene.World.ItemAsync("action", inSprint: false);
        var own = await scene.World.Seed.PointAsync(await scene.World.AgentRetroAsync(), new RetroSeedPoint(RetroCategory.Improve, "Own."));
        var theirs = await scene.PointAsync(PointText);
        await scene.World.Seed.ActionAsync(new RetroSeedAction(itemId, PointIds: [own, theirs]));

        var detail = await DetailAsync(itemId);

        Ids(detail).ShouldBe([own]);
        detail.GetProperty("pointProjects").EnumerateObject().ShouldBeEmpty();
        detail.GetProperty("hiddenPoints").GetInt32().ShouldBe(1);
        detail.GetProperty("action").GetProperty("pointCount").GetInt32().ShouldBe(2);
        detail.GetRawText().ShouldNotContain(PointText);
        detail.GetRawText().ShouldNotContain(theirs.ToString());

        await scene.JoinOtherAsync();
        (await DetailAsync(itemId)).GetRawText().ShouldContain(PointText);
    }

    [Test]
    public async Task ActionDetail_WhenMembershipIsArchived_ShouldHideThePoints()
    {
        await using var scene = await SceneAsync(SeedIds.Users.Joel);
        var itemId = await scene.World.ItemAsync("action", inSprint: false);
        var theirs = await scene.PointAsync(PointText);
        await scene.World.Seed.ActionAsync(new RetroSeedAction(itemId, PointIds: [theirs]));
        (await DetailAsync(itemId)).GetRawText().ShouldContain(PointText);
        await scene.World.Connection.ExecuteAsync(
            "UPDATE project_member SET archived_at = now() WHERE project_id = @project AND user_id = @user", new { project = scene.Other.Id, user = SeedIds.Users.Joel });

        var detail = await DetailAsync(itemId);

        Ids(detail).ShouldBeEmpty();
        detail.GetProperty("hiddenPoints").GetInt32().ShouldBe(1);
        detail.GetProperty("action").GetProperty("pointCount").GetInt32().ShouldBe(1);
        detail.GetProperty("action").GetProperty("workItemId").GetGuid().ShouldBe(itemId);
        detail.GetRawText().ShouldNotContain(PointText);
    }

    [Test]
    public async Task ActionDetail_WhenSameProject_ShouldHaveNoPointProjectsAndNoneHidden()
    {
        await using var world = await World.CreateAsync(await OpenDatabaseAsync());
        var point = await world.Seed.PointAsync(await world.AgentRetroAsync(), new RetroSeedPoint(RetroCategory.Improve, "Own."));
        var itemId = await world.ItemAsync("action", inSprint: false);
        await world.Seed.ActionAsync(new RetroSeedAction(itemId, PointIds: [point]));

        var detail = await DetailAsync(itemId);

        Ids(detail).ShouldBe([point]);
        detail.GetProperty("pointProjects").EnumerateObject().ShouldBeEmpty();
        detail.GetProperty("hiddenPoints").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task ActionDetail_WhenACrossProjectActionIsRemoved_ShouldHaveNoPointsAndNoneHidden()
    {
        await using var scene = await SceneAsync(SeedIds.Users.Priya);
        var removed = await new WorkItemBuilder(scene.World.Project.Id).WithType("action").WithStateNamed("Removed").InsertAsync(scene.World.Connection);
        var own = await scene.World.Seed.PointAsync(await scene.World.AgentRetroAsync(), new RetroSeedPoint(RetroCategory.Improve, "Own."));
        var theirs = await scene.PointAsync(PointText);
        await scene.World.Seed.ActionAsync(new RetroSeedAction(removed, PointIds: [own, theirs]));

        var detail = await DetailAsync(removed);

        Ids(detail).ShouldBeEmpty();
        detail.GetProperty("pointProjects").EnumerateObject().ShouldBeEmpty();
        detail.GetProperty("hiddenPoints").GetInt32().ShouldBe(0);
        detail.GetProperty("action").GetProperty("pointCount").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task RetroCard_WhenTheActionIsInAProjectIAmNotIn_ShouldHideItsTitleAndSprint()
    {
        await using var scene = await SceneAsync(SeedIds.Users.Priya);
        var (onItem, actionId) = await ActionedElsewhereAsync(scene);

        var (body, action, point) = await CardAsync(onItem);

        body.ShouldContain("Point actioned elsewhere");
        body.ShouldNotContain(ActionTitle);
        body.ShouldNotContain(SprintName);
        point.GetProperty("decision").GetString().ShouldBe("actioned");
        action.GetProperty("workItemId").GetGuid().ShouldBe(actionId);
        action.GetProperty("key").GetString()!.ShouldStartWith(scene.OtherKey + "-");
        action.GetProperty("state").GetProperty("name").GetString().ShouldBe("New");
        action.GetProperty("title").GetString().ShouldBe(HiddenTitle);
        action.GetProperty("sprint").ValueKind.ShouldBe(JsonValueKind.Null);

        await scene.JoinOtherAsync();
        var joined = (await CardAsync(onItem)).Body;
        joined.ShouldContain(ActionTitle);
        joined.ShouldContain(SprintName);
    }

    [Test]
    public async Task RetroCard_WhenTheActionIsInAnotherProjectOfMine_ShouldShowItsTitle()
    {
        await using var scene = await SceneAsync(SeedIds.Users.Joel);
        var (onItem, _) = await ActionedElsewhereAsync(scene);

        var (_, action, _) = await CardAsync(onItem);

        action.GetProperty("title").GetString().ShouldBe(ActionTitle);
        action.GetProperty("sprint").GetProperty("name").GetString().ShouldBe(SprintName);
    }

    [Test]
    public async Task RetroCard_WhenThereIsNoSignedInUser_ShouldHideTheTitleOfAnotherProjectsAction()
    {
        await using var scene = await SceneAsync(SeedIds.Users.Joel);
        var (onItem, _) = await ActionedElsewhereAsync(scene);
        var retro = await scene.World.Connection.QuerySingleAsync<Guid>("SELECT id FROM retrospective WHERE work_item_id = @onItem", new { onItem });

        var card = (await Host.Services.GetRequiredService<IRetroCards>().LoadAsync([retro], CancellationToken.None)).Single();

        var point = card.Points.Single();
        point.Decision.ShouldBe(RetroDecision.Actioned);
        var action = point.Action.ShouldNotBeNull();
        action.Title.ShouldBe(HiddenTitle);
        action.Sprint.ShouldBeNull();
    }

    // A retro on a story of my project whose one point is actioned by an item of the other project, in a sprint there.
    private static async Task<(Guid OnItem, Guid ActionId)> ActionedElsewhereAsync(Scene scene)
    {
        var onItem = await scene.World.ItemAsync("story");
        var retro = await scene.World.Seed.RetroAsync(new RetroSeedRetro(SeedIds.Users.Joel, WorkItemId: onItem, AgentName: $"agent-{Guid.NewGuid():N}"));
        var point = await scene.World.Seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.Improve, "Point actioned elsewhere"));
        var sprint = await RetroArrangement.SprintAsync(scene.World.Connection, scene.Other.Id, SprintName, new DateOnly(2026, 2, 2), new DateOnly(2026, 2, 15));
        var actionId = await new WorkItemBuilder(scene.Other.Id).WithType("action").WithTitle(ActionTitle).WithSprint(sprint).InsertAsync(scene.World.Connection);
        await new RetroSeed(scene.World.Connection, scene.Other.Id).ActionAsync(new RetroSeedAction(actionId, PointIds: [point]));
        return (onItem, actionId);
    }

    private static List<Guid> Ids(JsonElement detail) => [.. detail.GetProperty("points").EnumerateArray().Select(point => point.GetProperty("id").GetGuid())];

    private async Task<Scene> SceneAsync(Guid otherMember)
    {
        var world = await World.CreateAsync(await OpenDatabaseAsync());
        await CrossProjectArrangement.RekeyAsync(world.Connection, world.Project.Id);
        var (other, key) = await CrossProjectArrangement.ProjectAsync(world.Connection, (otherMember, ProjectRole.Member));
        return new Scene(world, other, key);
    }

    private async Task<JsonElement> DetailAsync(Guid itemId)
    {
        using var response = await Api.GetAsync($"/api/retros/actions/{itemId}");
        return await ReadAsync(response, HttpStatusCode.OK);
    }

    private async Task<(string Body, JsonElement Action, JsonElement Point)> CardAsync(Guid itemId)
    {
        using var response = await Api.GetAsync($"/api/work-items/{itemId}/retros");
        var json = await ReadAsync(response, HttpStatusCode.OK);
        var point = json.GetProperty("cards")[0].GetProperty("points")[0];
        return (json.GetRawText(), point.GetProperty("action"), point);
    }

    private sealed record Scene(World World, ArrangedProject Other, string OtherKey) : IAsyncDisposable
    {
        public async Task<Guid> PointAsync(string text)
        {
            var seed = new RetroSeed(World.Connection, Other.Id);
            var sprint = await RetroArrangement.SprintAsync(World.Connection, Other.Id, $"Away {Guid.NewGuid():N}", new DateOnly(2026, 1, 5), new DateOnly(2026, 1, 18));
            var retro = await seed.RetroAsync(new RetroSeedRetro(SeedIds.Users.Priya, RetroRole.SubAgent, SprintId: sprint, AgentName: $"agent-{Guid.NewGuid():N}"));
            return await seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.Improve, text));
        }

        public Task JoinOtherAsync()
            => World.Connection.ExecuteAsync(
                "INSERT INTO project_member (id, project_id, user_id, role) VALUES (@id, @project, @user, 'member')",
                new { id = Guid.NewGuid(), project = Other.Id, user = SeedIds.Users.Joel });

        public ValueTask DisposeAsync() => World.DisposeAsync();
    }
}
