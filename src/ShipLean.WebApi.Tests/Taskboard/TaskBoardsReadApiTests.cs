using Dapper;
using Npgsql;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Views;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Taskboard;

// The Task boards list's numbers: which Features are listed, what each row counts, and the No Feature row.
[TestFixture]
public class TaskBoardsReadApiTests : ApiFixture
{
    private NoFeatureArrangement _work = null!;

    [OneTimeSetUp]
    public async Task ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        _work = await NoFeatureArrangement.InsertAsync(Api, connection, "TBNF");
    }

    [Test]
    public async Task TaskBoards_WhenWorkHasNoFeature_ShouldSummariseIt()
    {
        var list = await ReadAsync(_work.ProjectId);

        list.NoFeature.ShouldBe(NoFeatureArrangement.Summary);
    }

    [Test]
    public async Task TaskBoards_WhenOnlyAnActionItemHasNoFeature_ShouldNotCountIt()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ProjectAsync("TBAC");
        await new WorkItemBuilder(project).WithType("action").WithTitle("Action item").InsertAsync(connection);

        var list = await ReadAsync(project);

        list.NoFeature.ShouldBe(new NoFeatureSummaryDto(0, 0, 0, null, null, null, 0));
    }

    [Test]
    public async Task TaskBoards_WhenFeatureIsClosed_ShouldNotListIt()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ProjectAsync("TBCL");
        await Feature(project, "Closed").WithStateNamed("Closed").InsertAsync(connection);
        await Feature(project, "Removed").WithStateNamed("Removed").InsertAsync(connection);
        await TriageStateAsync(connection, project, "feature");
        await Feature(project, "In Triage").WithStateNamed("Triage").InsertAsync(connection);
        await Feature(project, "New one").InsertAsync(connection);
        await Feature(project, "Started").WithStateNamed("Active").InsertAsync(connection);

        var list = await ReadAsync(project);

        // Started first, then backlog order.
        list.Features.Select(f => f.Title).ShouldBe(["Started", "New one"]);
    }

    [Test]
    public async Task TaskBoards_WhenFeatureIsNested_ShouldCountUnderItsRoot()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ProjectAsync("TBNE");
        await TriageStateAsync(connection, project, "story");
        WorkItemBuilder Item(string type, string title) => new WorkItemBuilder(project).WithType(type).WithTitle(title);
        var root = await Item("feature", "Root").InsertAsync(connection);
        var child = await Item("feature", "Child").WithParent(root).InsertAsync(connection);
        var removedChild = await Item("feature", "Removed child").WithParent(child).WithStateNamed("Removed").InsertAsync(connection);
        await Item("story", "Direct").WithParent(root).WithStateNamed("Closed").WithPoints(5).InsertAsync(connection);
        await Item("story", "Under the child").WithParent(child).WithStateNamed("Active").WithPoints(3).InsertAsync(connection);
        await Item("bug", "Resolved").WithParent(child).WithStateNamed("Resolved").WithPoints(2).InsertAsync(connection);
        await Item("story", "Under a removed Feature").WithParent(removedChild).WithPoints(1).InsertAsync(connection);
        await Item("story", "In Triage").WithParent(root).WithStateNamed("Triage").WithPoints(8).InsertAsync(connection);
        await Item("story", "Removed story").WithParent(root).WithStateNamed("Removed").WithPoints(13).InsertAsync(connection);
        await Item("action", "Action item").WithParent(root).InsertAsync(connection);
        // Under a finished Feature with nothing unfinished above it: listed on its own, so nothing unfinished disappears.
        var done = await Item("feature", "Done parent").WithStateNamed("Closed").InsertAsync(connection);
        await Item("feature", "Open under done").WithParent(done).InsertAsync(connection);
        // Under an unfinished one through a finished one: counted there, not listed.
        var doneBetween = await Item("feature", "Done between").WithParent(root).WithStateNamed("Closed").InsertAsync(connection);
        await Item("feature", "Open below done").WithParent(doneBetween).InsertAsync(connection);

        var list = await ReadAsync(project);

        list.Features.Select(f => f.Title).ShouldBe(["Root", "Open under done"]);
        var row = list.Features[0];
        // Three Features under it that are not Removed; the Removed one's story still counts.
        (row.FeaturesUnder, row.StoriesClosed, row.StoriesInProgress, row.StoriesTotal).ShouldBe((3, 1, 2, 6));
        (row.PointsDone, row.PointsInProgress, row.PointsTotal).ShouldBe((5m, 5m, 19m));
        await ShouldMatchBoardAsync(project, row);
    }

    [Test]
    public async Task TaskBoards_WhenTheProjectEstimatesInTokens_ShouldGiveTokensAndNoPoints()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ProjectAsync("TBTK");
        await connection.ExecuteAsync("UPDATE project SET estimate_unit = 'tokens' WHERE id = @project", new { project });
        var feature = await Feature(project, "Tokens").InsertAsync(connection);
        var story = await new WorkItemBuilder(project).WithType("story").WithTitle("Story").WithParent(feature).WithPoints(3).InsertAsync(connection);
        await new WorkItemBuilder(project).WithType("story").WithTitle("Unestimated").WithParent(feature).InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = 40000 WHERE id = @story", new { story });

        var list = await ReadAsync(project);

        var row = list.Features.ShouldHaveSingleItem();
        (row.PointsDone, row.PointsInProgress, row.PointsTotal).ShouldBe((null, null, null));
        row.Tokens.ShouldNotBeNull().Total.ShouldBe(40000);
        await ShouldMatchBoardAsync(project, row);
    }

    [Test]
    public async Task TaskBoards_WhenNoStoryHasPoints_ShouldGiveNullPointsAndCountTheStories()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ProjectAsync("TBNP");
        var feature = await Feature(project, "No points").InsertAsync(connection);
        WorkItemBuilder Story(string title) => new WorkItemBuilder(project).WithType("story").WithTitle(title).WithParent(feature);
        await Story("Done").WithStateNamed("Closed").InsertAsync(connection);
        await Story("Started").WithStateNamed("Active").InsertAsync(connection);
        await Story("Not started").InsertAsync(connection);

        var list = await ReadAsync(project);

        var row = list.Features.ShouldHaveSingleItem();
        (row.StoriesClosed, row.StoriesInProgress, row.StoriesTotal).ShouldBe((1, 1, 3));
        (row.PointsDone, row.PointsInProgress, row.PointsTotal).ShouldBe((null, null, null));
        await ShouldMatchBoardAsync(project, row);
    }

    [Test]
    public async Task TaskBoards_WhenAFeatureIsUnderATriageFeature_ShouldListIt()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ProjectAsync("TBUT");
        await TriageStateAsync(connection, project, "feature");
        var triage = await Feature(project, "In Triage").WithStateNamed("Triage").InsertAsync(connection);
        var under = await Feature(project, "Under Triage").WithParent(triage).InsertAsync(connection);
        await new WorkItemBuilder(project).WithType("story").WithTitle("Story").WithParent(under).InsertAsync(connection);

        var list = await ReadAsync(project);

        var row = list.Features.ShouldHaveSingleItem();
        (row.Title, row.StoriesTotal).ShouldBe(("Under Triage", 1));
        await ShouldMatchBoardAsync(project, row);
    }

    [Test]
    public async Task TaskBoards_WhenATriageFeatureIsUnderAListedOne_ShouldCountItThere()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ProjectAsync("TBTU");
        await TriageStateAsync(connection, project, "feature");
        var root = await Feature(project, "Root").InsertAsync(connection);
        var triage = await Feature(project, "In Triage").WithParent(root).WithStateNamed("Triage").InsertAsync(connection);
        await new WorkItemBuilder(project).WithType("story").WithTitle("Story").WithParent(triage).InsertAsync(connection);

        var list = await ReadAsync(project);

        var row = list.Features.ShouldHaveSingleItem();
        (row.Title, row.FeaturesUnder, row.StoriesTotal).ShouldBe(("Root", 1, 1));
        await ShouldMatchBoardAsync(project, row);
    }

    [Test]
    public async Task TaskBoards_WhenAFeatureIsUnderAnEpic_ShouldListIt()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ProjectAsync("TBEP");
        var epic = await new WorkItemBuilder(project).WithType("epic").WithTitle("Epic").InsertAsync(connection);
        var feature = await Feature(project, "Under an Epic").WithParent(epic).InsertAsync(connection);
        await new WorkItemBuilder(project).WithType("story").WithTitle("Story").WithParent(feature).InsertAsync(connection);

        var list = await ReadAsync(project);

        var row = list.Features.ShouldHaveSingleItem();
        (row.Title, row.FeaturesUnder, row.StoriesTotal).ShouldBe(("Under an Epic", 0, 1));
        await ShouldMatchBoardAsync(project, row);
    }

    // The list reads every Feature at once: a few hundred of them, each with its own story.
    [Test]
    public async Task TaskBoards_WhenThereAreHundredsOfFeatures_ShouldGiveEachItsOwnNumbers()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ProjectAsync("TBMA");
        for (var i = 1; i <= 300; i++)
        {
            var feature = await Feature(project, $"Feature {i}").InsertAsync(connection);
            await new WorkItemBuilder(project).WithType("story").WithTitle("Story").WithParent(feature).WithPoints(i).InsertAsync(connection);
        }

        var list = await ReadAsync(project);

        list.Features.Count.ShouldBe(300);
        list.Features.Select(f => (f.Title, f.StoriesTotal, f.PointsTotal))
            .ShouldBe(Enumerable.Range(1, 300).Select(i => ($"Feature {i}", 1, (decimal?)i)));
    }

    private static WorkItemBuilder Feature(Guid project, string title) => new WorkItemBuilder(project).WithType("feature").WithTitle(title);

    // The row's numbers against the header of the board that Feature's row opens.
    private async Task ShouldMatchBoardAsync(Guid project, TaskBoardFeatureDto row)
    {
        var header = (await Api.GetAsync<FeatureBoardViewDto>($"api/projects/{project}/work-items/by-key/{row.Key}/feature-board")).Header;

        (row.FeaturesUnder, row.StoriesClosed, row.StoriesTotal, row.Tokens).ShouldBe((header.FeaturesUnder, header.StoriesClosed, header.StoriesTotal, header.Tokens));
        if (row.Tokens is null)
        {
            (row.PointsDone, row.PointsTotal).ShouldBe((header.PointsClosed, header.PointsTotal));
        }
    }

    private Task<TaskBoardsDto> ReadAsync(Guid project) => Api.GetAsync<TaskBoardsDto>($"api/projects/{project}/task-boards");

    private async Task<Guid> ProjectAsync(string key)
    {
        using var response = await Api.PostJsonAsync("api/projects", new ProjectCreate($"Task boards {key}", key, null, [], [1, 2, 3, 4, 5], null));
        return (await response.ReadAsync<ProjectDto>()).Id;
    }

    // Sorted last, so that an item arranged without a state doesn't start in Triage.
    private static Task TriageStateAsync(NpgsqlConnection connection, Guid project, string type) => connection.ExecuteAsync(
        "INSERT INTO state (id, project_id, type, name, category, sort_order, is_intake) VALUES (gen_random_uuid(), @project, @type, 'Triage', 'proposed', 100, true)",
        new { project, type });
}
