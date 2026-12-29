using Dapper;
using Npgsql;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Taskboard;

// The Taskboard and the board of one Feature in a token project (SHIP-177 contract C3).
[TestFixture]
public class TaskboardTokenApiTests : ApiFixture
{
    [Test]
    public async Task Taskboard_WhenStoryHasNoOwnEstimate_ShouldShowTheSumOfItsTasks()
    {
        await using var connection = await TokenProjectAsync();
        var story = await AddAsync(connection, "story", sprint: SeedIds.Sprints.Sprint24);
        var first = await AddAsync(connection, "task", story, 30_000);
        var second = await AddAsync(connection, "task", story, 40_000);
        await connection.ExecuteAsync("UPDATE work_item SET story_points = 5 WHERE id = ANY(@ids)", new { ids = new[] { story, first } });

        var view = await Api.GetAsync<TaskboardViewDto>($"api/sprints/{SeedIds.Sprints.Sprint24}/taskboard");

        var row = view.Rows.Single(r => r.Parent?.Id == story);
        row.Parent!.Tokens.ShouldBe(new TokenEstimateDto(null, 70_000, 70_000, 0, false));
        row.Parent.Points.ShouldBeNull();
        var tasks = row.Cells.SelectMany(c => c.Tasks).ToDictionary(t => t.Id);
        tasks[first].Tokens.ShouldBe(new TokenEstimateDto(30_000, null, 30_000, 0, false));
        tasks[first].Points.ShouldBeNull();
        tasks[second].Tokens.ShouldBe(new TokenEstimateDto(40_000, null, 40_000, 0, false));
    }

    [Test]
    public async Task FeatureBoard_WhenFeatureHasOwnEstimate_ShouldShowItInTheHeader()
    {
        await using var connection = await TokenProjectAsync();
        var feature = await AddAsync(connection, "feature", estimate: 600_000);
        var open = await AddAsync(connection, "story", feature, 200_000);
        await AddAsync(connection, "bug", feature, 100_000, state: "Closed");
        await AddAsync(connection, "story", feature);
        await connection.ExecuteAsync("UPDATE work_item SET story_points = 8 WHERE id = @open", new { open });

        var view = await ViewAsync(connection, feature);

        view.Header.Tokens.ShouldBe(new TokenTotalDto(600_000, 600_000, 0));
        view.Sections.Single().Tokens.ShouldBe(new TokenTotalDto(300_000, 200_000, 1));
        view.Header.PointsTotal.ShouldBeNull();
        view.Header.PointsClosed.ShouldBeNull();
        view.Sections.Single().PointsTotal.ShouldBeNull();
        view.Rows.Single(r => r.Parent.Id == open).Parent.Tokens.ShouldBe(new TokenEstimateDto(200_000, null, 200_000, 0, false));
        view.Rows.ShouldAllBe(r => r.Parent.Points == null);
    }

    [Test]
    public async Task FeatureBoard_WhenFeatureHasNothingEstimatedOrUnder_ShouldCountItAsUnestimated()
    {
        await using var connection = await TokenProjectAsync();
        var feature = await AddAsync(connection, "feature");

        var view = await ViewAsync(connection, feature);

        view.Header.Tokens.ShouldBe(new TokenTotalDto(0, 0, 1));
    }

    [Test]
    public async Task FeatureBoard_WhenProjectInPoints_ShouldSendNoTokens()
    {
        await using var connection = await ProjectAsync("points");
        var feature = await AddAsync(connection, "feature");
        var story = await AddAsync(connection, "story", feature);
        await connection.ExecuteAsync("UPDATE work_item SET story_points = 8 WHERE id = @story", new { story });

        var view = await ViewAsync(connection, feature);

        view.Header.Tokens.ShouldBeNull();
        view.Header.PointsTotal.ShouldBe(8m);
        view.Sections.Single().Tokens.ShouldBeNull();
        view.Rows.Single().Parent.Tokens.ShouldBeNull();
    }

    private async Task<FeatureBoardViewDto> ViewAsync(NpgsqlConnection connection, Guid feature)
    {
        var key = await connection.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @feature", new { feature });
        return await Api.GetAsync<FeatureBoardViewDto>($"api/projects/{SeedIds.Projects.Ship}/work-items/by-key/{key}/feature-board");
    }

    private Task<NpgsqlConnection> TokenProjectAsync() => ProjectAsync("tokens");

    private async Task<NpgsqlConnection> ProjectAsync(string unit)
    {
        var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET estimate_unit = @unit WHERE id = @id", new { unit, id = SeedIds.Projects.Ship });
        return connection;
    }

    private static async Task<Guid> AddAsync(
        NpgsqlConnection connection, string type, Guid? parent = null, long? estimate = null, string? state = null, Guid? sprint = null)
    {
        var builder = new WorkItemBuilder(SeedIds.Projects.Ship).WithType(type);
        if (parent is { } parentId)
        {
            builder.WithParent(parentId);
        }

        if (state is not null)
        {
            builder.WithStateNamed(state);
        }

        if (sprint is { } sprintId)
        {
            builder.WithSprint(sprintId);
        }

        var id = await builder.InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = @estimate WHERE id = @id", new { estimate, id });
        return id;
    }
}
