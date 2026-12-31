using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Demos.Data;
using ShipLean.Application.Features.Mcp.Backlog;
using ShipLean.Application.Features.Timeline;
using ShipLean.Application.Features.Timeline.Delays;
using ShipLean.Application.Features.Timeline.Facts;
using ShipLean.Application.Features.WorkItems.Reads.Estimates;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts;
using ShipLean.Contracts.Retros;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Retros;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Retros;

namespace ShipLean.WebApi.Tests.Demos;

// The sprint demo's data over one busy sprint, against what the reader gave before its part builder was shared with the Feature demo:
// whole, and trimmed to a few small budgets. A change to the pinned file is a change to what sprint demos are filmed from.
[TestFixture]
public class SprintDemoDataUnchangedTests
{
    private static readonly Guid Joel = SeedIds.Users.Joel;
    private static readonly DateTimeOffset T0 = new(2026, 2, 17, 9, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    [Test]
    public async Task SprintDemoData_WhenRead_ShouldBeUnchanged()
    {
        DapperTypeHandlers.Register();
        await using var database = await ShipLeanDatabase.CloneSeedAsync();
        await using var source = NpgsqlDataSource.Create(DatabaseServices.PinUtc(database.ConnectionString));
        await using var connection = await database.OpenAsync();
        var project = await ArrangedProject.CreateAsync(connection, "PIN", (Joel, ProjectRole.Member));
        var sprint = await ArrangeAsync(new DemoDataWorld(connection, project));
        var clock = new FakeTimeProvider(T0.AddDays(30));
        var facts = new TimelineFactsReader(source);
        var backlog = new BacklogReads(source);
        var reader = new SprintDemoDataReader(
            source, backlog, new FeatureTimelineReads(facts, clock), new FeatureDelaysReader(facts, backlog, clock), new TokenEstimates(source));

        var data = await reader.ReadAsync(sprint);
        var actual = new JsonObject
        {
            ["whole"] = JsonSerializer.SerializeToNode(data, Json),
            ["trimmed"] = JsonSerializer.SerializeToNode(SprintDemoDataBudget.Apply(data, maxBytes: 2800), Json),
            // Both Features fully trimmed, down to losing Why and Measure.
            ["trimmedTo2300"] = JsonSerializer.SerializeToNode(SprintDemoDataBudget.Apply(data, maxBytes: 2300), Json),
            // Stories back, with some of the timing, retro and attachments still cut.
            ["trimmedTo3400"] = JsonSerializer.SerializeToNode(SprintDemoDataBudget.Apply(data, maxBytes: 3400), Json),
            // Every Feature whole, with the other work and the sprint retro cut.
            ["trimmedTo4500"] = JsonSerializer.SerializeToNode(SprintDemoDataBudget.Apply(data, maxBytes: 4500), Json),
        }.ToJsonString(Json);

        var pinned = await File.ReadAllTextAsync(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "demos", "sprint-demo-data-pinned.json"));
        actual.ShouldBe(pinned.TrimEnd(), StringCompareShould.IgnoreLineEndings);
    }

    private static async Task<Guid> ArrangeAsync(DemoDataWorld world)
    {
        var connection = world.Connection;
        await connection.ExecuteAsync("UPDATE project SET repo_url = 'https://github.com/example/shop', repo_base_branch = 'main' WHERE id = @Id", new { world.Project.Id });
        var older = await SprintAsync(world, "Sprint 1", new DateOnly(2026, 1, 5));
        await SprintAsync(world, "Sprint 2", new DateOnly(2026, 1, 19));
        var earlier = await SprintAsync(world, "Sprint 3", new DateOnly(2026, 2, 2));
        var sprint = await SprintAsync(world, "Sprint 4", new DateOnly(2026, 2, 16));
        await connection.ExecuteAsync("UPDATE sprint SET goal = 'Ship it' WHERE id = @sprint", new { sprint });

        var finished = await world.ItemAsync("feature", "Finished long ago", state: "Closed", description: "## Why\n\nOld.\n\n- **Measure:** Old numbers.");
        await world.SetAsync(finished, "Old goal");
        await world.FinishedAtAsync(finished, new DateTimeOffset(2026, 1, 20, 12, 0, 0, TimeSpan.Zero));
        await world.ItemAsync("story", "Old story", parent: finished, sprint: older);

        var checkout = await world.ItemAsync("feature", "Checkout", description: "## Why\n\nShoppers drop out.\n\n- **Measure (to confirm):** Completion rate.");
        await world.SetAsync(checkout, "One step");
        await world.AttachmentAsync(checkout, "layout.png");
        var pay = await world.ItemAsync("story", "Pay", parent: checkout, sprint: sprint, points: 3, tags: ["wave:1"], description: new string('s', 700), criteria: ["Pay on the page", "See a receipt"]);
        var refund = await world.ItemAsync("story", "Refund", parent: checkout, sprint: sprint, points: 2, tags: ["wave:2"]);
        var bug = await world.ItemAsync("bug", "Totals are off", parent: checkout, sprint: sprint);
        var build = await world.ItemAsync("task", "Build the step", parent: pay);
        var test = await world.ItemAsync("task", "Test the step", parent: refund);
        await world.CreatedAtAsync(T0.AddHours(-1), checkout, pay, refund, bug, build, test);
        await world.MoveAsync(build, 2, T0, "Active");
        await world.MoveAsync(build, 3, T0.AddHours(4), "Resolved");
        await world.MoveAsync(test, 2, T0.AddHours(36), "Active");
        await world.MoveAsync(test, 3, T0.AddHours(46), "Resolved");
        await world.LinkAsync(build, "https://github.com/example/shop/pull/12", "PR 12");
        await new TestSupport.Builders.CommentBuilder(build).WithBody("Review · round 1").InsertAsync(connection);

        var coupons = await world.ItemAsync("feature", "Coupons");
        await world.ItemAsync("story", "Coupon box", parent: coupons, sprint: sprint);
        await world.ItemAsync("story", "Loose story", sprint: sprint, points: 1);

        var own = await world.Seed.RetroAsync(new RetroSeedRetro(Joel, WorkItemId: checkout, SprintId: sprint));
        var viaStory = await world.Seed.RetroAsync(new RetroSeedRetro(Joel, WorkItemId: pay, SprintId: sprint, AgentName: "a1"));
        var whole = await world.Seed.RetroAsync(new RetroSeedRetro(Joel, RetroRole.Person, SprintId: sprint));
        await world.Seed.PointAsync(own, new RetroSeedPoint(RetroCategory.WentWell, "Small slices merged quickly."));
        await world.Seed.PointAsync(viaStory, new RetroSeedPoint(RetroCategory.WentBadly, new string('p', 500)));
        await world.Seed.PointAsync(whole, new RetroSeedPoint(RetroCategory.Improve, "Pin the image."));

        var action = await world.ItemAsync("action", "Ask for the merge");
        await connection.ExecuteAsync(
            "INSERT INTO retro_action (work_item_id, project_id, raised_sprint_id) VALUES (@action, @Id, @sprint)", new { action, world.Project.Id, sprint });
        var analysis = await world.AnalysisAsync(T0.AddDays(20), sprintId: sprint);
        await world.DelayAsync(analysis, checkout, "betweenTasks", "Nobody picked it up.", "Say who is next.", action);
        var before = await world.AnalysisAsync(T0.AddDays(1), sprintId: earlier);
        await world.DelayAsync(before, coupons, "blocked", "A wait.", "Unblock sooner.");
        return sprint;
    }

    private static async Task<Guid> SprintAsync(DemoDataWorld world, string name, DateOnly start)
    {
        var id = await RetroArrangement.SprintAsync(world.Connection, world.Project.Id, name, start, start.AddDays(13));
        await world.Connection.ExecuteAsync("UPDATE sprint SET rollover_status = 'decided' WHERE id = @id", new { id });
        return id;
    }
}
