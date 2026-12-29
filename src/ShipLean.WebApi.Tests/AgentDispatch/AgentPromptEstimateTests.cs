using System.Xml.Linq;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Rendering;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch;

// The promptContext of a started session names the estimate, not points, in a token project (SHIP-177).
[TestFixture]
public class AgentPromptEstimateTests : ApiFixture
{
    private AgentSessionStarter Starter => Host.Services.GetRequiredService<AgentSessionStarter>();

    [Test]
    public async Task Prompt_WhenEstimated_ShouldNameTheEstimate()
    {
        await using var database = await OpenDatabaseAsync();
        var (item, _) = await ArrangeAsync(database, tokens: true, own: 60_000, points: 5);

        var issue = await StartAsync(database, item);

        issue.Element("estimate")!.Value.ShouldBe("60k");
        issue.Element("points").ShouldBeNull();
    }

    [Test]
    public async Task Prompt_WhenSumOfTasks_ShouldSaySo()
    {
        await using var database = await OpenDatabaseAsync();
        var (item, project) = await ArrangeAsync(database, tokens: true, own: null, points: null);
        var task = await new WorkItemBuilder(project).WithType("task").WithParent(item).InsertAsync(database);
        await database.ExecuteAsync("UPDATE work_item SET estimate_tokens = 590000 WHERE id = @task", new { task });

        var issue = await StartAsync(database, item);

        issue.Element("estimate")!.Value.ShouldBe("Σ590k");
    }

    [Test]
    public async Task Prompt_WhenNotEstimated_ShouldNameNeither()
    {
        await using var database = await OpenDatabaseAsync();
        var (item, _) = await ArrangeAsync(database, tokens: true, own: null, points: 5);

        var issue = await StartAsync(database, item);

        issue.Element("estimate").ShouldBeNull();
        issue.Element("points").ShouldBeNull();
    }

    [Test]
    public async Task Prompt_WhenProjectInPoints_ShouldNotChange()
    {
        await using var database = await OpenDatabaseAsync();
        var (item, _) = await ArrangeAsync(database, tokens: false, own: 60_000, points: 5);

        var issue = await StartAsync(database, item);

        issue.Element("points")!.Value.ShouldBe("5");
        issue.Element("estimate").ShouldBeNull();
    }

    // A board automation (#262) starts its session by another door; it renders the same context.
    [Test]
    public async Task Prompt_WhenStartedByAnAutomation_ShouldNameTheEstimate()
    {
        await using var database = await OpenDatabaseAsync();
        var (item, _) = await ArrangeAsync(database, tokens: true, own: 60_000, points: 5);

        var outcome = await Starter.StartAutomationAsync(
            item, SeedIds.Users.Joel, null, "Go on.", new AgentTransitionInput("New", "Active"), (_, _, _) => Task.FromResult(true), CancellationToken.None);

        outcome.SessionId.ShouldNotBeNull();
        var issue = await IssueAsync(database, item);
        issue.Element("estimate")!.Value.ShouldBe("60k");
        issue.Element("points").ShouldBeNull();
    }

    private async Task<(Guid Item, Guid Project)> ArrangeAsync(NpgsqlConnection database, bool tokens, long? own, int? points)
    {
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arranged.CreateItemAsync(Api);
        if (tokens)
        {
            await ProjectEstimates.UseTokensAsync(database, arranged.Project.Id);
        }

        await database.ExecuteAsync("UPDATE work_item SET estimate_tokens = @own, story_points = @points WHERE id = @id", new { own, points, id = item.Id });
        return (item.Id, arranged.Project.Id);
    }

    private async Task<XElement> StartAsync(NpgsqlConnection database, Guid item)
    {
        var outcome = await Starter.StartAsync(item, SeedIds.Users.Joel, null, null, CancellationToken.None);
        outcome.SessionId.ShouldNotBeNull();
        return await IssueAsync(database, item);
    }

    private static async Task<XElement> IssueAsync(NpgsqlConnection database, Guid item)
    {
        var body = AgentDispatchArrange.BodyOf((await AgentDispatchArrange.DeliveriesAsync(database, item)).ShouldHaveSingleItem());
        return XDocument.Parse("<root>" + body["promptContext"]!.GetValue<string>() + "</root>").Root!.Element("issue")!;
    }
}
