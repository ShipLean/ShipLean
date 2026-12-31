using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Views;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Backlog.Stories;
using ShipLean.WebApi.Tests.Taskboard;

namespace ShipLean.WebApi.Tests.Backlog.Levels;

// The in-progress counts the progress bars draw: a Feature's agrees with its Task boards row, and the No parent rows count them too.
[TestFixture]
public class LevelBacklogProgressApiTests : ApiFixture
{
    [Test]
    public async Task Features_WhenWorkIsStarted_ShouldAgreeWithTheTaskBoardsRow()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ProjectAsync("PRAG");
        var feature = await Item(project, "feature", "Root").InsertAsync(connection);
        var nested = await Item(project, "feature", "Nested").WithParent(feature).InsertAsync(connection);
        var removed = await Item(project, "feature", "Removed").WithParent(feature).WithStateNamed("Removed").InsertAsync(connection);
        await Item(project, "story", "Not started").WithParent(feature).InsertAsync(connection);
        await Item(project, "story", "Active").WithParent(nested).WithStateNamed("Active").InsertAsync(connection);
        await Item(project, "bug", "Resolved").WithParent(feature).WithStateNamed("Resolved").InsertAsync(connection);
        await Item(project, "story", "Under a removed Feature").WithParent(removed).WithStateNamed("Active").InsertAsync(connection);
        await Item(project, "action", "Active action item").WithParent(feature).WithStateNamed("Active").InsertAsync(connection);
        await Item(project, "story", "Done").WithParent(feature).WithStateNamed("Closed").InsertAsync(connection);
        await Item(project, "story", "Removed story").WithParent(feature).WithStateNamed("Removed").InsertAsync(connection);

        var backlog = await Api.GetBacklogAsync($"api/projects/{project}/backlogs/features");
        var list = await Api.GetAsync<TaskBoardsDto>($"api/projects/{project}/task-boards");

        var bar = backlog.Rows.Single(row => row.Id == feature).Rollups.Where(r => WorkItemTypeRules.IsStoryLevel(r.Type)).ToList();
        var listed = list.Features.ShouldHaveSingleItem();
        var counts = (Done: bar.Sum(r => r.Closed), InProgress: bar.Sum(r => r.InProgress), Total: bar.Sum(r => r.Open + r.Closed));
        counts.ShouldBe((1, 4, 6));
        counts.ShouldBe((listed.StoriesClosed, listed.StoriesInProgress, listed.StoriesTotal));
    }

    [Test]
    public async Task NoParentRows_WhenWorkIsStarted_ShouldCountItInProgress()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ProjectAsync("PRNP");
        await Item(project, "feature", "Not started").InsertAsync(connection);
        await Item(project, "feature", "Active").WithStateNamed("Active").InsertAsync(connection);
        // A story-level item with no Feature, under a Feature that makes the Stories tree have a group to sit after.
        var grouped = await Item(project, "feature", "Group").InsertAsync(connection);
        await Item(project, "story", "Grouped").WithParent(grouped).InsertAsync(connection);
        await Item(project, "story", "Loose").InsertAsync(connection);
        await Item(project, "story", "Loose active").WithStateNamed("Active").InsertAsync(connection);
        await Item(project, "bug", "Loose resolved").WithStateNamed("Resolved").InsertAsync(connection);

        var features = await Api.GetBacklogAsync($"api/projects/{project}/backlogs/features?mode=tree");
        var stories = await Api.GetBacklogAsync($"api/projects/{project}/backlog?mode=tree");

        features.Rows.Single(row => row.Kind == BacklogRowKind.NoParentGroup).Rollups
            .ShouldBe([new RollupCountDto(WorkItemTypeId.Feature, 3, 0, 0, 0, 1)]);
        stories.Rows.Single(row => row.Kind == BacklogRowKind.NoParentGroup).Rollups.ShouldBe(
        [
            new RollupCountDto(WorkItemTypeId.Story, 2, 0, 0, 0, 1),
            new RollupCountDto(WorkItemTypeId.Bug, 1, 0, 0, 0, 1),
        ]);
    }

    private static WorkItemBuilder Item(Guid project, string type, string title) =>
        new WorkItemBuilder(project).WithType(type).WithTitle(title);

    private async Task<Guid> ProjectAsync(string key)
    {
        using var response = await Api.PostJsonAsync("api/projects", new ProjectCreate($"Progress {key}", key, null, [], [1, 2, 3, 4, 5], null));
        return (await response.ReadAsync<ProjectDto>()).Id;
    }
}
