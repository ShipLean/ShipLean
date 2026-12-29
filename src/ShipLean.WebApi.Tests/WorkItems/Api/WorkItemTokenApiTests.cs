using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Dapper;
using ShipLean.Contracts;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.WorkItems.Api;

// A work item, its children and its history in a project that estimates in tokens (SHIP-177). Each test has a project of its own.
[TestFixture]
public class WorkItemTokenApiTests : ApiFixture
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    [Test]
    public async Task Get_WhenStoryHasNoOwnEstimate_ShouldGiveTheSumOfItsTasksAndEachTasksOwn()
    {
        var project = await ProjectAsync();
        var story = await ItemAsync(project, "story");
        var first = await ItemAsync(project, "task", story, 60_000);
        var second = await ItemAsync(project, "task", story, 40_000);
        var unsized = await ItemAsync(project, "task", story);

        var item = await GetAsync(story);

        item.Tokens.ShouldBe(new TokenEstimateDto(null, 100_000, 100_000, 1, false));
        item.Points.ShouldBeNull();
        item.Children.ToDictionary(c => c.Id, c => c.Tokens?.Own).ShouldBe(
            new Dictionary<Guid, long?> { [first] = 60_000, [second] = 40_000, [unsized] = null }, ignoreOrder: true);
        item.Children.ShouldAllBe(c => c.Tokens != null && c.Points == null);
    }

    [Test]
    public async Task Get_WhenFeature_ShouldGiveEachStorysNumber()
    {
        var project = await ProjectAsync();
        var feature = await ItemAsync(project, "feature");
        var sized = await ItemAsync(project, "story", feature, 500_000);
        var summed = await ItemAsync(project, "story", feature);
        await ItemAsync(project, "task", summed, 20_000);

        var item = await GetAsync(feature);

        item.Tokens.ShouldNotBeNull().ChildSum.ShouldBe(520_000);
        item.Children.ToDictionary(c => c.Id, c => c.Tokens).ShouldBe(
            new Dictionary<Guid, TokenEstimateDto?>
            {
                [sized] = new(500_000, null, 500_000, 0, false),
                [summed] = new(null, 20_000, 20_000, 0, false),
            },
            ignoreOrder: true);
    }

    [Test]
    public async Task Patch_WhenStale_ShouldGiveTheirEstimateInTheConflict()
    {
        var project = await ProjectAsync();
        var story = await ItemAsync(project, "story");
        var revision = (await GetAsync(story)).Revision;
        await PatchAsync(story, revision, 60_000);

        using var response = await Api.PatchJsonAsync($"api/work-items/{story}", Patch(revision, "estimateTokens", 1_000));

        var conflict = await ReadAsync<ConflictDto>(response, HttpStatusCode.Conflict);
        conflict.Current.Tokens.ShouldNotBeNull().Own.ShouldBe(60_000);
    }

    [Test]
    public async Task History_WhenEstimateChanged_ShouldReadInShortForm()
    {
        var project = await ProjectAsync();
        var story = await ItemAsync(project, "story");
        var revision = (await GetAsync(story)).Revision;
        await PatchAsync(story, revision, 60_000);
        await PatchAsync(story, revision + 1, 1_250_000);
        await PatchAsync(story, revision + 2, null);

        var lines = await EstimateLinesAsync(story, "estimateTokens");

        lines.Select(c => (c.FromLabel, c.ToLabel)).ShouldBe([("1.25m", null), ("60k", "1.25m"), (null, "60k")]);
    }

    [Test]
    public async Task History_WhenProjectSwitched_ShouldKeepOldPointsLines()
    {
        var project = await ProjectAsync(tokens: false);
        var story = await ItemAsync(project, "story");
        var revision = (await GetAsync(story)).Revision;
        using (var response = await Api.PatchJsonAsync($"api/work-items/{story}", Patch(revision, "points", 5)))
        {
            await ReadAsync<WriteResult>(response);
        }

        await UseTokensAsync(project);

        var line = (await EstimateLinesAsync(story, "points")).ShouldHaveSingleItem();
        line.To.GetDecimal().ShouldBe(5m);
        line.FromLabel.ShouldBeNull();
        line.ToLabel.ShouldBeNull();
    }

    [Test]
    public async Task Get_WhenProjectInPoints_ShouldSendNoTokens()
    {
        var project = await ProjectAsync(tokens: false);
        var story = await ItemAsync(project, "story", points: 8);
        await ItemAsync(project, "task", story, points: 3);

        var item = await GetAsync(story);

        item.Tokens.ShouldBeNull();
        item.Points.ShouldBe(8m);
        var child = item.Children.ShouldHaveSingleItem();
        child.Tokens.ShouldBeNull();
        child.Points.ShouldBe(3m);
    }

    [Test]
    public async Task History_WhenEstimateIsZero_ShouldReadZero()
    {
        var project = await ProjectAsync();
        var story = await ItemAsync(project, "story");
        var revision = (await GetAsync(story)).Revision;
        await PatchAsync(story, revision, 0);

        var line = (await EstimateLinesAsync(story, "estimateTokens")).ShouldHaveSingleItem();

        (line.FromLabel, line.ToLabel).ShouldBe((null, "0"));
    }

    [Test]
    public async Task Get_WhenPointsWereLeftBeforeTheSwitch_ShouldSendNoPoints()
    {
        var project = await ProjectAsync(tokens: false);
        var story = await ItemAsync(project, "story", points: 8);
        await ItemAsync(project, "task", story, points: 3);
        await UseTokensAsync(project);

        var item = await GetAsync(story);

        item.Points.ShouldBeNull();
        item.Children.ShouldHaveSingleItem().Points.ShouldBeNull();
    }

    private static JsonObject Patch(int expectedRevision, string field, long? value)
        => new() { ["expectedRevision"] = expectedRevision, ["changes"] = new JsonObject { [field] = new JsonObject { ["value"] = value } } };

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.OK)
    {
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(status, text);
        return JsonSerializer.Deserialize<T>(text, Wire)!;
    }

    private async Task<WorkItemDto> GetAsync(Guid id)
    {
        using var response = await Api.GetAsync($"api/work-items/{id}");
        return await ReadAsync<WorkItemDto>(response);
    }

    private async Task PatchAsync(Guid id, int revision, long? estimate)
    {
        using var response = await Api.PatchJsonAsync($"api/work-items/{id}", Patch(revision, "estimateTokens", estimate));
        await ReadAsync<WriteResult>(response);
    }

    private async Task<IReadOnlyList<Contracts.Persisted.FieldChange>> EstimateLinesAsync(Guid id, string field)
    {
        using var response = await Api.GetAsync($"api/work-items/{id}/history");
        var history = await ReadAsync<HistoryDto>(response);
        return [.. history.Revisions.SelectMany(r => r.Changes).Where(c => c.Field == field)];
    }

    private async Task<ArrangedProject> ProjectAsync(bool tokens = true)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Member));
        if (tokens)
        {
            await UseTokensAsync(project);
        }

        return project;
    }

    private async Task UseTokensAsync(ArrangedProject project)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET estimate_unit = 'tokens' WHERE id = @Id", new { project.Id });
    }

    private async Task<Guid> ItemAsync(ArrangedProject project, string type, Guid? parent = null, long? estimate = null, decimal? points = null)
    {
        await using var connection = await OpenDatabaseAsync();
        var builder = new WorkItemBuilder(project.Id).WithType(type).WithState(project.State(Enum.Parse<WorkItemTypeId>(type, true), "New"));
        if (parent is { } under)
        {
            builder.WithParent(under);
        }

        if (points is { } value)
        {
            builder.WithPoints(value);
        }

        var id = await builder.InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = @estimate WHERE id = @id", new { id, estimate });
        return id;
    }
}
