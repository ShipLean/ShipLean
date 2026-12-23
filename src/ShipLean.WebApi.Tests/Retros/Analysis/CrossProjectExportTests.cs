using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Retros;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Retros;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Retros.Analysis;

// export_retro_points' open_actions when an action item of another project holds points of the exported one.
[TestFixture]
public class CrossProjectExportTests : McpFixture
{
    protected override bool WithProbeTools => false;

    [Test]
    public async Task Export_WhenAnotherProjectsActionHoldsMyPoint_ShouldListItOnce()
    {
        await using var connection = await OpenDatabaseAsync();
        var mine = await SideAsync(connection, SeedIds.Users.Joel);
        var other = await SideAsync(connection, SeedIds.Users.Joel);
        var own = await mine.ActionAsync("Own action", await mine.PointAsync("a"));
        var shared = await other.ActionAsync("Shared action", await mine.PointAsync("b"), await mine.PointAsync("c"), await other.PointAsync("d"));
        await other.ActionAsync("Only their points", await other.PointAsync("e"));
        var unlinked = await mine.PointAsync("f");
        await other.ActionAsync("Link archived", unlinked);
        var archived = await mine.PointAsync("g");
        await other.ActionAsync("Point archived", archived);
        var gone = await mine.PointAsync("h");
        await other.ActionAsync("Retro archived", gone);
        var closed = await other.ActionAsync("Closed action", await mine.PointAsync("i"));
        await connection.ExecuteAsync("UPDATE retro_action_point SET archived_at = now() WHERE point_id = @unlinked", new { unlinked });
        await connection.ExecuteAsync("UPDATE retro_point SET archived_at = now() WHERE id = @archived", new { archived });
        await connection.ExecuteAsync("UPDATE retrospective SET archived_at = now() WHERE id = (SELECT retrospective_id FROM retro_point WHERE id = @gone)", new { gone });
        await connection.ExecuteAsync("UPDATE work_item SET state_id = @state WHERE id = @closed", new { state = other.Project.State(ShipLean.Contracts.Refs.WorkItemTypeId.Action, "Closed"), closed });

        var actions = (await ExportAsync(mine)).GetProperty("open_actions").EnumerateArray().ToList();

        actions.Select(action => action.GetProperty("title").GetString()).ShouldBe(["Own action", "Shared action"]);
        actions[1].GetProperty("key").GetString().ShouldBe(await KeyAsync(connection, shared));
        actions[1].GetProperty("point_count").GetInt32().ShouldBe(3);
        actions[0].GetProperty("key").GetString().ShouldBe(await KeyAsync(connection, own));
    }

    [Test]
    public async Task Export_WhenIAmNotInThatProject_ShouldLeaveItOut()
    {
        await using var connection = await OpenDatabaseAsync();
        var mine = await SideAsync(connection, SeedIds.Users.Joel);
        var other = await SideAsync(connection, SeedIds.Users.Priya);
        await mine.ActionAsync("Own action", await mine.PointAsync("a"));
        var secret = await other.ActionAsync("Secret action title", await mine.PointAsync("b"));
        var key = await KeyAsync(connection, secret);

        var outside = await ExportAsync(mine);
        var member = Guid.NewGuid();
        await connection.ExecuteAsync(
            "INSERT INTO project_member (id, project_id, user_id, role) VALUES (@member, @project, @user, 'member')", new { member, project = other.Project.Id, user = SeedIds.Users.Joel });
        var inside = await ExportAsync(mine);
        await connection.ExecuteAsync("UPDATE project_member SET archived_at = now() WHERE id = @member", new { member });
        var left = await ExportAsync(mine);

        outside.GetProperty("open_actions").EnumerateArray().Select(action => action.GetProperty("title").GetString()).ShouldBe(["Own action"]);
        outside.GetRawText().ShouldNotContain("Secret action title");
        outside.GetRawText().ShouldNotContain(key);
        inside.GetRawText().ShouldContain("Secret action title");
        inside.GetRawText().ShouldContain(key);
        left.GetRawText().ShouldContain("Own action");
        left.GetRawText().ShouldNotContain("Secret action title");
    }

    private static async Task<Side> SideAsync(NpgsqlConnection connection, Guid member)
    {
        var (project, key) = await CrossProjectArrangement.ProjectAsync(connection, (member, ProjectRole.Member));
        var sprint = await RetroArrangement.SprintAsync(connection, project.Id, "S1", new DateOnly(2026, 1, 5), new DateOnly(2026, 1, 18));
        return new Side(connection, project, key, sprint);
    }

    private static Task<string> KeyAsync(NpgsqlConnection connection, Guid item) => connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @item", new { item });

    private async Task<JsonElement> ExportAsync(Side side)
    {
        var token = await TokenAsync(TestUser.Joel, ReadOnly);
        var reply = await CallToolAsync(token, "export_retro_points", $$"""{"project":"{{side.Key}}","sprint":"S1"}""");
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    private sealed record Side(NpgsqlConnection Connection, ArrangedProject Project, string Key, Guid Sprint)
    {
        private RetroSeed Seed { get; } = new(Connection, Project.Id);

        public async Task<Guid> PointAsync(string text)
        {
            var retro = await Seed.RetroAsync(new RetroSeedRetro(SeedIds.Users.Joel, RetroRole.SubAgent, SprintId: Sprint, AgentName: $"agent-{Guid.NewGuid():N}"));
            return await Seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, text));
        }

        // Created in the order the calls are made, which is the order open_actions lists them in.
        public async Task<Guid> ActionAsync(string title, params Guid[] points)
        {
            var item = await new WorkItemBuilder(Project.Id).WithType("action").WithTitle(title).InsertAsync(Connection);
            await Seed.ActionAsync(new RetroSeedAction(item, PointIds: points));
            return item;
        }
    }
}
