using System.Net;
using Dapper;
using Npgsql;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Views;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Taskboard;

// A project of its own, so nothing else in it is without a Feature, holding one of each case the Task boards list and the
// No Feature board must agree on: a story under a Feature, a parentless story with a task under it that has points, a
// parentless bug, a loose task still on an old sprint, a Removed story and an action item. Only Joel is a member.
// Summary is what both reads answer for it.
public sealed record NoFeatureArrangement(
    Guid ProjectId, Guid Feature, Guid StoryUnderFeature, Guid Story, Guid StoryTask, Guid Bug, Guid LooseTask, Guid OldSprint,
    Guid RemovedStory, Guid ActionItem)
{
    // Stories and bugs: the parentless story (Active, 5 points) and bug (Closed, 2 points). The task's points never count.
    public static NoFeatureSummaryDto Summary { get; } = new(1, 2, 2, 5, 7, 1);

    public static async Task<NoFeatureArrangement> InsertAsync(ApiClient api, NpgsqlConnection connection, string key)
    {
        using var response = await api.PostJsonAsync("api/projects", new ProjectCreate($"No Feature {key}", key, null, [], [1, 2, 3, 4, 5], null));
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var project = (await response.ReadAsync<ProjectDto>()).Id;
        WorkItemBuilder Item(string type, string title) => new WorkItemBuilder(project).WithType(type).WithTitle(title);

        var sprint = Guid.NewGuid();
        await connection.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@sprint, @project, 'Old sprint', '2020-01-06', '2020-01-17')",
            new { sprint, project });
        var feature = await Item("feature", "Checkout").InsertAsync(connection);
        var under = await Item("story", "Under a Feature").WithParent(feature).WithPoints(3).InsertAsync(connection);
        var story = await Item("story", "Loose story").WithStateNamed("Active").WithPoints(5).InsertAsync(connection);
        var storyTask = await Item("task", "Task of the loose story").WithParent(story).WithPoints(1).InsertAsync(connection);
        var bug = await Item("bug", "Loose bug").WithStateNamed("Closed").WithPoints(2).InsertAsync(connection);
        var loose = await Item("task", "Loose task").WithSprint(sprint).WithPoints(8).InsertAsync(connection);
        var removed = await Item("story", "Removed story").WithStateNamed("Removed").WithPoints(13).InsertAsync(connection);
        var action = await Item("action", "Action item").InsertAsync(connection);
        return new NoFeatureArrangement(project, feature, under, story, storyTask, bug, loose, sprint, removed, action);
    }
}
